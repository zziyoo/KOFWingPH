using System.Text.Json;
using System.IO.Compression;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if(args.Length<4)throw new ArgumentException("ExchangeCheck PRODUCTS EXCHANGE SINGLES SEQUENCES [route filter ...]");
var bundle=new Bundle(args[0]);
var ext=File.ReadAllBytes(args[1]);
var stage=new StageDefinition(-160,160,0,0);
using var doc=JsonDocument.Parse(ext);
var sites=new Dictionary<(int,int),int>();
foreach(var m in doc.RootElement.GetProperty("moves").EnumerateArray())
{
    var lengths=m.GetProperty("track").GetProperty("durations").Deserialize<int[]>()!;
    foreach(var c in m.GetProperty("controllers").EnumerateArray())
    {
        if(c.GetProperty("kind").GetString()!="hitdef")continue;
        var condition=c.GetProperty("group")[0];
        int element=int.Parse(condition.GetProperty("args")[0].GetProperty("value").GetString()!);
        sites[(m.GetProperty("state").GetInt32(),lengths.Take(element-1).Sum()+1)]=c.GetProperty("line").GetInt32();
    }
}
int checks=0,hits=0,blocks=0,restores=0,cases=0,chains=0,total=0,fail=0;
var trace=new GroundTrace(doc.RootElement);
int nativeSound=0,coreSound=0,soundDrift=0;
var sample=bundle.Load(ext);
var scope=new Scope();
var altered=ext.ToArray();altered[^1]^=1;
scope.Reject(-1,"tampered product",()=>bundle.Load(altered));
bool quick=args.Length>4;
foreach(int z in new[]{0,1})
{
    var sim=BattleSimulation.ForMixedOwnedBattle(sample,z,stage);
    if(!quick||args.Contains("--scope"))scope.Host(z,sim,BattleSimulation.ForMixedOwnedBattle(bundle.Previous(),z,stage));
    var replay=BattleSimulation.ForMixedOwnedBattle(bundle.Load(ext),z,stage);
    foreach(var route in ExchangeCase.Cases(z))
    {
        var label=route.Label;
        if(quick&&!args.Skip(4).Any(label.Contains))continue;
        var path=Path.Combine(route.Series?args[3]:Path.Combine(args[2],"observer"),label+".log.gz");
        using var inputFile=new GZipStream(File.OpenRead(path),CompressionMode.Decompress);
        using var reader=new StreamReader(inputFile);
        var rows=reader.ReadToEnd().Split('\n').Where(s=>s.StartsWith("Q80 ")).ToArray();
        int gap=route.Gap;
        var oracle=new Native(path,z,route.Own,route.Keys,gap,route.Guard,rows,
            (n,time)=>sites.GetValueOrDefault((n,time)),route.Series?route.Keys:null);
        var live=new BattleSession(sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),simulation:sim);
        int t=0;
        try
        {
            for(;t<route.Duration;t++)
            {
                var input=route.Input(t);
                var old=live.CurrentState;
                live.StepExact(1,_=>input);
                var step=live.LastCommittedStep!;
                if(step.State.Frame!=t+1||live.CurrentState!=step.State||live.Scheduler.TotalSteps!=t+1)
                    throw new InvalidDataException("BattleSession commit drift");
                oracle.Compare(step.State,step.Events);
                trace.Compare(z,rows[t],old,step,route.Series);
                scope.Check(sim,route,step.State);
                if(!quick)
                {
                    var again=replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(old)),input);
                    if(!BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(again.State))||
                        !step.Events.SequenceEqual(again.Events))throw new InvalidDataException("Replay divergence");
                    restores++;
                }
            }
            oracle.Done();
            if(live.CurrentState.Fighters.Any(x=>x.SourceActualNeutralHost is not
                {Root:{State:0,Attack:null},OwnedRound:{Control:true,Reaction:null,GuardHit:null,Match.Special.Relation:null}}))
                throw new InvalidDataException("Did not regain actual control");
            checks+=oracle.Checks;hits+=oracle.Hits;blocks+=oracle.Blocks;cases++;
            if(route.Series)chains++;
            if(!route.Series)
            {
                nativeSound+=oracle.NativeSounds;coreSound+=oracle.CoreSounds;soundDrift+=oracle.SoundDifferences;
            }
            total+=t;
            Console.WriteLine($"OK {label} {oracle.Hits}/{oracle.Blocks}");
        }
        catch(Exception ex)
        {
            Console.WriteLine($"FAIL {label} {t}: {ex.Message}\n{ex.StackTrace?.Split('\n')[0]}");fail++;
        }
    }
}
Console.WriteLine($"observer checks={trace.Checks} activations={trace.Activations} HitBy={trace.Filters} pushes={trace.Pushes} single-sounds(native/core/diff frames)={nativeSound}/{coreSound}/{soundDrift}");
Console.WriteLine($"negatives={scope.Count} cases={cases} chains={chains} frames={total} checks={checks} restores={restores} hits={hits} blocks={blocks} failures={fail}");
if(fail!=0||cases==0||!quick&&(cases!=98||chains!=12||total!=33868||total!=restores||
    scope.Count!=69||hits!=109||blocks!=75||trace.Activations!=88||trace.Filters!=116||
    trace.Pushes!=4||soundDrift!=0||nativeSound!=505||coreSound!=nativeSound))
    throw new InvalidDataException("Exchange gate not closed");
