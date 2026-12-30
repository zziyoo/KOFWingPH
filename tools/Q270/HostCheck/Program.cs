using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// This is deliberately an end-to-end admission gate, not a receiver-only
// test. Until a new candidate entry is linked, the Q269 endpoint must fail
// on the real sweep request. Do not widen the old loader to make it green.
var bundle=new Bundle(args[0]);
var exchange=File.ReadAllBytes(args[1]);
var attack=File.ReadAllBytes(args[3]);var receiver=File.ReadAllBytes(args[4]);
var prior=bundle.LoadSweep(exchange,attack,receiver);
var stage=new StageDefinition(-160,160,0,0);
int cases=0,frames=0,failed=0,wakeChecks=0,landingChecks=0,rejects=0;
void Reject(Action action,string label)
{
    try{action();throw new InvalidDataException("accepted "+label);}
    catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.Text.Json.JsonException){rejects++;}
}
byte[] Changed(byte[] source){var copy=source.ToArray();copy[^1]^=1;return copy;}
Reject(()=>bundle.LoadSweep(exchange,Changed(attack),receiver),"tampered attack body");
Reject(()=>bundle.LoadSweep(exchange,attack,Changed(receiver)),"tampered receiver profile");
var protectionMethod=typeof(SourceActualNeutralProgram).GetMethod("InspectSweepProtection",BindingFlags.Instance|BindingFlags.NonPublic)!;
static InputBits Translate(int native)
{
    if((native&~(2|4|8|16|32|128|256))!=0)
        throw new InvalidDataException("unexpected native input");
    InputBits input=0;
    foreach(var (mask,button) in new[]{
        (2,InputBits.Down),(4,InputBits.Left),(8,InputBits.Right),(16,InputBits.LightKick),
        (32,InputBits.HeavyKick),(128,InputBits.LightPunch),(256,InputBits.HeavyPunch)})
        if((native&mask)!=0)input|=button;
    return input;
}
static int Parse(string text)=>int.Parse(text,CultureInfo.InvariantCulture);
static float Float(string text)=>float.Parse(text,CultureInfo.InvariantCulture);
static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}

foreach(string path in Directory.GetFiles(args[2],"*.gz").Order())
{
    string label=Path.GetFileNameWithoutExtension(path);
    if(args.Length>5&&!args.Skip(5).Any(label.Contains))continue;
    string[] key=label.Split('-');
    int zeroSeat=Parse(key[1]),gap=Parse(key[2]);
    var simulation=BattleSimulation.ForMixedOwnedBattle(prior,zeroSeat,stage);
    var replay=BattleSimulation.ForMixedOwnedBattle(bundle.LoadSweep(exchange,attack,receiver),zeroSeat,stage);
    var legacy=BattleSimulation.ForMixedOwnedBattle(bundle.Load(exchange),zeroSeat,stage);
    var session=new BattleSession(simulation.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),simulation:simulation);
    int frame=0;long previousDraws=0;bool liveNegative=false,retiredNegative=false;
    Reject(()=>legacy.Step(session.CurrentState,FrameInput.Empty(0)),"old entry accepts sweep authority");
    try
    {
        using var file=File.OpenRead(path);using var gzip=new GZipStream(file,CompressionMode.Decompress);
        using var reader=new StreamReader(gzip);
        while(reader.ReadLine() is string line)
        {
            if(!line.StartsWith("Q80 "))continue;
            var words=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            Check(Parse(words[1])==frame,"native tick discontinuity");
            var fields=words.Skip(2).ToDictionary(w=>w.Split('=',2)[0],w=>w.Split('=',2)[1].Split('/'));
            // Physical input in the native harness is a test vector. The
            // actual Core match independently computes all states and timing.
            InputBits a=Translate(Parse(fields["input"][0])),b=Translate(Parse(fields["input"][1]));
            var input=new FrameInput(frame,zeroSeat==0?a:b,zeroSeat==0?b:a);
            var old=session.CurrentState;
            session.StepExact(1,_=>input);
            var step=session.LastCommittedStep!;
            var restored=replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(old)),input);
            Check(BattleCheckpoint.Write(step.State).SequenceEqual(BattleCheckpoint.Write(restored.State))
                &&step.Events.SequenceEqual(restored.Events),"restore divergence");
            var rng=step.State.SourceRandom??throw new InvalidDataException("missing native random state");
            Check(rng.Seed==Parse(fields["seed"][0])&&rng.Draws-previousDraws==Parse(fields["calls"][0]),"native RNG");
            previousDraws=rng.Draws;
            for(int owner=0;owner<2;owner++)
            {
                var actual=step.State.Fighter(owner==0?zeroSeat:1-zeroSeat);
                var source=actual.SourceActualNeutralHost!;
                var native=fields[owner==0?"A":"D"];
                Check(source.Root.State==Parse(native[0]),"native state");
                Check(source.Root.Time==Parse(native[1]),"native state clock");
                Check(source.Root.Animation==Parse(native[2]),"native animation");
                Check(source.OwnedRound!.Control==bool.Parse(native[3]),"native control");
                Check(MathF.Abs(BitConverter.UInt32BitsToSingle(source.Root.PositionX)-Float(native[5]))<1e-5f,
                    "native position");
                Check(source.Root.Facing==Parse(native[9]),"native facing");
                Check(source.Root.ContactFreeze==Parse(fields["pause"][owner]),"native contact pause");
                if(owner==0)
                {
                    var slots=new[]{1,14,9,17};
                    for(int i=0;i<slots.Length;i++)Check(source.Root.Variables[slots[i]]==Parse(fields["vars"][i]),$"native owner global {slots[i]} native={fields["vars"][i]} core={source.Root.Variables[slots[i]]}");
                }
                if(source.OwnedRound.Sweep is {} sweep)
                {
                    if(!liveNegative&&sweep.ActiveTicks==3&&key[3]=="none")
                    {
                        liveNegative=true;
                        int seat=actual.Id;
                        var next=FrameInput.Empty(step.State.Frame);
                        void Bad(SourceSweepReceipt r,string why)=>Reject(()=>simulation.Step(
                            Negative.Fixture(step.State,seat,source with{OwnedRound=source.OwnedRound with{Sweep=r}}),next),why);
                        simulation.Step(Negative.Fixture(step.State,seat,source),next);
                        Bad(sweep with{Cursor=sweep.Cursor with{ProfileIdentity="wrong"}}, "foreign profile");
                        Bad(sweep with{OriginX=sweep.OriginX^1}, "origin drift");
                        Bad(sweep with{Cursor=sweep.Cursor with{FallTime=sweep.Cursor.FallTime+1}}, "reaction clock");
                    }
                    Check(sweep.Cursor.PositionY==BitConverter.SingleToUInt32Bits(Float(native[7]))&&
                        sweep.Cursor.VelocityY==BitConverter.SingleToUInt32Bits(Float(native[8])),"native sweep Y");
                    var clocks=fields[owner==0?"trip0":"trip1"];
                    if(sweep.Cursor.State==5110&&sweep.Cursor.Time==1&&fields.TryGetValue("snd",out var sounds)&&sounds[0]!="")
                    {
                        int side=owner==0?zeroSeat:1-zeroSeat;
                        var nativeCue=sounds.Select(v=>v.Split(':')).Single(v=>v[0]==(owner==0?"A":"D")&&v[2]=="7");
                        Check(step.Events.Any(e=>e.SourceFighterId==side&&
                            (nativeCue[1]=="s"?e.ActualSound is {} sound&&sound.Group==7&&sound.Sample==Parse(nativeCue[3]):
                                e.ActualAux is {Kind:"commonsound",A:7} cue&&cue.B==Parse(nativeCue[3]))),"native landing cue");
                        landingChecks++;
                    }
                    Check(sweep.Cursor.Down==Parse(clocks[0])&&sweep.Cursor.FallTime==Parse(clocks[3])&&
                        sweep.Cursor.FallCount==Parse(fields[owner==0?"aghv":"ghv"][7]),"native sweep clocks");
                }
                if(!retiredNegative&&key[3]=="none"&&source.OwnedRound.Match?.SweepHistory?.LastOrDefault() is {} finished&&
                    finished.ContactFrame+finished.ActiveTicks==frame)
                {
                    retiredNegative=true;
                    var next=FrameInput.Empty(step.State.Frame);
                    simulation.Step(Negative.Fixture(step.State,actual.Id,source),next);
                    var bad=source with{OwnedRound=source.OwnedRound with{Match=source.OwnedRound.Match with{
                        SweepHistory=new[]{finished with{Cursor=finished.Cursor with{FallTime=finished.Cursor.FallTime+1}}}}}};
                    Reject(()=>simulation.Step(Negative.Fixture(step.State,actual.Id,bad),next),"retired sweep clock");
                }
                if(fields.TryGetValue(owner==0?"wake0":"wake1",out var wake))
                {
                    var target=step.State.Fighter(owner==0?1-zeroSeat:zeroSeat).SourceActualNeutralHost!;
                    bool nearWake(SourceActualNeutralHostState h)=>h.OwnedRound?.Sweep is {Cursor.State:5120}||
                        h.OwnedRound?.Match?.SweepHistory?.LastOrDefault() is {} last&&
                        frame-last.ContactFrame-last.ActiveTicks<=14;
                    if(nearWake(source)||nearWake(target))
                    {
                        var result=protectionMethod.Invoke(prior,new object[]{source,target})!;
                        var type=result.GetType();
                        var keys=new[]{"Mask0","Time0","Mask1","Time1"};
                        for(int i=0;i<keys.Length;i++)Check((int)type.GetProperty(keys[i])!.GetValue(result)! == Parse(wake[i]),
                            $"native wake {owner} {keys[i]}");
                        wakeChecks++;
                    }
                }
                Check(actual.Health==Parse(fields["life"][owner])&&actual.Power==Parse(fields["pow"][owner]),
                    "native settlement");
            }
            frame++;
        }
        Check(session.CurrentState.Fighters.All(f=>f.SourceActualNeutralHost is
            {Root.State:0,OwnedRound.Control:true}),"both owners did not regain control");
        cases++;frames+=frame;
    }
    catch(Exception ex)
    {
        Console.WriteLine($"FAIL {label} frame {frame}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}");
        failed++;
    }
}
Console.WriteLine($"Mixed sweep: {cases} cases, {frames} ticks, {failed} failures, {wakeChecks} wake masks, {landingChecks} landing cues, {rejects} authority rejections");
int required=args.Length>5?cases:Directory.GetFiles(args[2],"*.gz").Length;
return failed==0&&cases==required&&cases>0?0:1;
