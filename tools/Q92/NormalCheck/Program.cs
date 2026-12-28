using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
if(args.Length is <2 or >3) throw new ArgumentException("NormalCheck PRIVATE_PRODUCTS PRIVATE_LOGS [--series | --cancel | --seat0 | --seat1 | filter]");
string[] names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
    "jump","air","owned_ko","peer_victory","commands","normals","crouch"];
var files=names.Select(name=>File.ReadAllBytes(Path.Combine(args[0],name+".json"))).ToArray();
SourceActualNeutralProgram Load()=>SourceActualNeutralProgram.ParseGroundNormalSession(
    files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],
    files[10],files[11],files[12],files[13],files[14],files[15],files[16]);
var stage=new StageDefinition(-160,160,0,0);
BattleSimulation Host(int seat)=>BattleSimulation.ForMixedOwnedBattle(Load(),seat,stage);
if(args.Length==3&&args[2]=="--cancel")
{
    Series.Cancel(args[1],Host);
    return 0;
}
if(args.Length==3&&args[2]=="--series")
{
    Series.Run(args[1],Host);
    return 0;
}
int hits=0,blocks=0,checks=0,ticks=0,fail=0,unsupported=0,passed=0,negative=0,voices=0,sounds=0,divergent=0;
int? slice=args.Length>2&&args[2] is "--seat0" or "--seat1"?args[2][^1]-'0':null;
bool quick=args.Length>2&&slice==null;
bool complete=!quick&&slice==null;
if(!quick)
{
    // Earlier match products contain valid archives for these owners, but
    // their checkpoints carry no authority to execute the new commands.
    int player=slice??0;
    var old=BattleSimulation.ForMixedOwnedBattle(SourceActualNeutralProgram.ParsePeerVictorySession(
        files[0],files[1],files[2],files[3],files[4],files[5],files[6],files[7],files[8],files[9],
        files[10],files[11],files[12],files[13]),player,stage);
    var current=Host(player);
    foreach(var (writer,reader) in new[]{(old,current),(current,old)})
    {
        var snap=BattleCheckpoint.Write(writer.CreateOwnedBattleStart(-35,35,1));
        try{reader.Step(BattleCheckpoint.Read(snap),FrameInput.Empty(0));}
        catch(ArgumentException){continue;}
        throw new InvalidDataException("Mixed ground checkpoint accepted under the wrong authority.");
    }
}
var starts=new Dictionary<(int,int),List<(BattleState state,IReadOnlyList<BattleEvent> events)>>();
var moves=new HashSet<(bool,int)>();
foreach(int z in new[]{0,1})
{
    if(slice!=null&&slice!=z)continue;
    var sim=Host(z);
    var replay=Host(z);
    foreach(string path in Directory.EnumerateFiles(args[1],$"*-{z}-*.log").Order())
    {
        var label=Path.GetFileNameWithoutExtension(path);
        if(quick&&!label.Contains(args[2]))continue;
        var bits=label.Split('-');
        bool own=bits[0]=="zero";
        string key=bits[2],guard=bits[4];
        int gap=int.Parse(bits[3]),seat=own?z:1-z;
        int press=key.StartsWith('d')?217:209;
        bool reject=own?key=="b"&&gap>=61:key=="a"&&gap<52||
            key is "y" or "b"&&(gap>=52||gap==50&&guard!="none"&&z==0);
        int tick=0;
        try
        {
            var compare=new Native(path,z,own,key,gap,guard);
            var state=sim.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1);
            if(!starts.TryGetValue((z,gap),out var history))starts[(z,gap)]=history=[];
            BattleState? before=null;
            int id=0;
            for(;tick<320;tick++)
            {
                if(tick<history.Count)
                {
                    state=history[tick].state;
                    compare.Compare(state,history[tick].events);
                    continue;
                }
                InputBits move=tick>=209&&tick<250&&press==217?InputBits.Down:0,back=0;
                if(tick==press)
                {
                    before=state;
                    move|=key.Last() switch{'a'=>InputBits.LightKick,'b'=>InputBits.HeavyKick,
                        'y'=>InputBits.HeavyPunch,'x'=>InputBits.LightPunch,_=>throw new InvalidDataException(key)};
                }
                if(tick>=press&&tick<press+24&&guard!="none")
                {
                    back=seat==0?InputBits.Right:InputBits.Left;
                    if(guard=="low"&&tick>press)back|=InputBits.Down;
                }
                var input=new FrameInput(state.Frame,seat==0?move:back,seat==0?back:move);
                if(reject&&tick==press)
                {
                    try{sim.Step(state,input);}
                    catch(ArgumentException ex) when(ex.Message.StartsWith("Unlinked ground command at "))
                    {
                        var native=File.ReadLines(path).Single(x=>x.StartsWith($"Q80 {tick} "));
                        var selected=native.Split(' ').Single(x=>x.StartsWith(own?"A=":"D="))[2..].Split('/')[0];
                        if(!ex.Message.EndsWith($"targeting {selected}."))
                            throw new InvalidDataException("Rejected the wrong source site");
                        unsupported++;
                        break;
                    }
                    throw new InvalidDataException("Unlinked attack did not fail at its -1 site");
                }
                var result=sim.Step(state,input);
                if(!quick)
                {
                    var again=replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input);
                    if(!BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))||
                       !result.Events.SequenceEqual(again.Events))throw new InvalidDataException("Replay divergence");
                    ticks++;
                }
                state=result.State;
                if(tick<209)history.Add((state,result.Events));
                compare.Compare(state,result.Events);
                if(tick==press)id=state.Fighter(seat).SourceActualNeutralHost!.Root.State;
                if(!quick&&before!=null)
                    negative+=Negative.Check(sim,before,z,own,key,gap,guard,state);
            }
            if(reject)continue;
            compare.Done();
            if(id==0||state.Fighters.Any(f=>f.SourceActualNeutralHost!.Root.State!=0||
               !f.SourceActualNeutralHost.OwnedRound!.Control))throw new InvalidDataException("Incomplete recovery");
            moves.Add((own,id));
            hits+=compare.Hits;
            blocks+=compare.Blocks;
            passed++;
            checks+=compare.Checks;
            sounds+=compare.CoreSounds;
            voices+=compare.NativeSounds;
            divergent+=compare.SoundDifferences;
            if(compare.SoundDifferences>0)Console.WriteLine($"snd {label} {compare.FirstSoundDifference}");
        }
        catch(Exception ex)
        {
            fail++;
            Console.WriteLine($"FAIL {label} t={tick} {ex.Message} {ex.StackTrace?.Split('\n')[0]}");
        }
    }
}
Console.WriteLine($"passed={passed} hits={hits} blocks={blocks} misses={passed-hits-blocks} failures={fail} unsupported={unsupported} negative={negative} moves={moves.Count} nativeChecks={checks} replay={ticks} sound={sounds}/{voices} differences={divergent}");
bool partialDrift=slice switch
{
    0=>(passed,hits,blocks,unsupported,voices,negative)!=(83,48,20,14,417,66),
    1=>(passed,hits,blocks,unsupported,voices,negative)!=(87,49,23,10,438,66),
    _=>false
};
return fail>0||partialDrift||quick&&passed+unsupported==0||!quick&&(divergent!=0||moves.Count!=14)||
    complete&&(unsupported!=24||passed!=170||hits!=97||blocks!=43||voices!=855||negative<132)?1:0;
