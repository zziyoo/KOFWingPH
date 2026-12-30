using System.IO.Compression;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Physical trials. The post-recovery direction is relative to the preceding
// committed facing. No choice is made from recorded control, contact or poses.
if(args.Length!=4)throw new ArgumentException("BridgeCheck PRIVATE_PRODUCTS EXCHANGE PRIVATE_BRIDGE CROSSED_WAITS");
var bundle=new Bundle(args[0]);
var ext=File.ReadAllBytes(args[1]);
var stage=new StageDefinition(-160,160,0,0);
BattleSimulation Host(int seat)=>BattleSimulation.ForMixedOwnedBattle(bundle.Load(ext),seat,stage);
static FrameInput Keys(int z,int tick,int wait,bool cancel,int direction)
{
    var forward=direction>0?InputBits.Right:InputBits.Left;
    int t=tick-wait;
    var k=(t-(cancel?222:212)) switch
    {
        -3=>InputBits.Down,-2=>InputBits.Down|forward,-1=>forward,0=>InputBits.LightKick,
        _=>InputBits.None
    };
    if(tick==209||cancel&&t==209)k=InputBits.LightKick;
    if(t is >=396 and <400)k=forward;
    if(t==402)k=InputBits.LightPunch;
    return z==0?new(tick,0,k):new(tick,k,0);
}
int releases=0,binds=0,paid=0,negatives=0;
int accepted=0,failed=0,frames=0,restored=0,checks=0,sounds=0,drift=0;
foreach(var (gap,wait,pathIndex) in new[]{(34,68,2),(40,80,2),(34,80,3),(40,68,3)})
foreach(int z in new[]{0,1})
foreach(bool cancel in new[]{false,true})
{
    string mode=cancel?"cancel":"direct";
    string label=$"observer-{z}-{mode}-{gap}";
    string path=Path.Combine(args[pathIndex],label+".log.gz");
    var sim=Host(z);
    var replay=Host(z);
    var live=new BattleSession(sim.CreateOwnedBattleStart(-gap/2,gap/2,1),simulation:sim);
    using var compressed=new GZipStream(File.OpenRead(path),CompressionMode.Decompress);
    using var reader=new StreamReader(compressed);
    var rows=reader.ReadToEnd().Split('\n').Where(x=>x.StartsWith("Q80 ")).ToArray();
    var oracle=new Native(path,z,rows);
    var audit=new TransferAudit(z,cancel);
    int tick=0;
    try
    {
        for(;tick<461+wait;tick++)
        {
            var old=live.CurrentState;
            var input=Keys(z,tick,wait,cancel,old.Fighter(1-z).SourceActualNeutralHost!.Root.Facing);
            live.StepExact(1,_=>input);
            var step=live.LastCommittedStep!;
            oracle.Compare(step.State,step.Events);
            audit.Check(sim,old,step);
            var again=replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(old)),input);
            if(!BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))||
                !step.Events.SequenceEqual(again.Events))throw new InvalidDataException("Replay divergence");
            restored++;
        }
        oracle.Done(tick);
        var q=live.CurrentState;
        var d=q.Fighter(1-z).SourceActualNeutralHost!.OwnedRound!;
        var receipt=d.Match!.Special!.Attack!;
        if(q.Fighters.Any(x=>x.SourceActualNeutralHost is not {Root.State:0,OwnedRound:{Control:true,
            Match.Special:{Relation:null,Bound:false}}}))throw new InvalidDataException("No control return");
        audit.Done(receipt);
        releases+=receipt.Released>=0?1:0;binds+=audit.BindTicks;paid+=audit.Payments;negatives+=audit.Refusals;
        checks+=oracle.Checks;sounds+=oracle.CoreSounds;drift+=oracle.SoundDifferences;
        Console.WriteLine($"OK {label} wait={wait} life={q.Fighter(z).Health} contacts={receipt.Contacts.Count} release={receipt.Released}");
        accepted++;frames+=tick;
    }
    catch(Exception e)
    {
        Console.WriteLine($"FAIL {label} wait={wait} {tick} {e.Message} {e.StackTrace?.Split('\n')[0]}");
        failed++;
    }
}
Console.WriteLine($"releases={releases} bound ticks={binds} payments={paid} negatives={negatives}");
Console.WriteLine($"bridges={accepted} failed={failed} ticks={frames} replays={restored} checks={checks} sounds={sounds} drift={drift}");
return failed>0||accepted!=16||frames!=8560||frames!=restored||releases!=12||binds!=168||
    paid!=52||negatives!=60||drift!=0||sounds!=232?1:0;
