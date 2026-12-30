using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// This is deliberately an end-to-end admission gate, not a receiver-only
// test. The Q270 endpoint must refuse the new borrowed authority.
var bundle=new Bundle(args[0]);
var exchange=File.ReadAllBytes(args[1]);
var attack=File.ReadAllBytes(args[3]);var receiver=File.ReadAllBytes(args[4]);
var borrowed=File.ReadAllBytes(args[5]);var globals=File.ReadAllBytes(args[6]);
var prior=bundle.LoadBorrowed(exchange,attack,receiver,borrowed,globals);
var stage=new StageDefinition(-160,160,0,0);
int cases=0,frames=0,failed=0,wakeChecks=0,landingChecks=0,rejects=0;
void Reject(Action action,string label)
{
    try{action();throw new InvalidDataException("accepted "+label);}
    catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.Text.Json.JsonException){rejects++;}
}
byte[] Changed(byte[] source){var copy=source.ToArray();copy[^1]^=1;return copy;}
Reject(()=>bundle.LoadBorrowed(exchange,Changed(attack),receiver,borrowed,globals),"tampered attack body");
Reject(()=>bundle.LoadBorrowed(exchange,attack,Changed(receiver),borrowed,globals),"tampered receiver profile");
Reject(()=>bundle.LoadBorrowed(exchange,attack,receiver,Changed(borrowed),globals),"tampered borrowed source");
Reject(()=>bundle.LoadBorrowed(exchange,attack,receiver,borrowed,Changed(globals)),"tampered borrowed globals");
var protection=typeof(SourceActualNeutralProgram).GetMethod("InspectSweepProtection",BindingFlags.Instance|BindingFlags.NonPublic)!;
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
    if(args.Length>7&&!args.Skip(7).Any(label.Contains))continue;
    string[] key=label.Split('-');
    int zeroSeat=Parse(key[1]),gap=Parse(key[2]);
    var simulation=BattleSimulation.ForMixedOwnedBattle(prior,zeroSeat,stage);
    var replay=BattleSimulation.ForMixedOwnedBattle(bundle.LoadBorrowed(exchange,attack,receiver,borrowed,globals),zeroSeat,stage);
    var legacy=BattleSimulation.ForMixedOwnedBattle(bundle.LoadSweep(exchange,attack,receiver),zeroSeat,stage);
    var session=new BattleSession(simulation.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),simulation:simulation);
    int frame=0;long previousDraws=0;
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
            Check(rng.Seed==Parse(fields["seed"][0])&&rng.Draws-previousDraws==Parse(fields["calls"][0]),$"native RNG: core {rng.Seed}/{rng.Draws-previousDraws}, native {fields["seed"][0]}/{fields["calls"][0]}");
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
                if(source.OwnedRound.BorrowedNormal is {} r)
                {
                    var c=r.Cursor;
                    Check(owner==1&&c.State==Parse(native[0])&&c.Time==Parse(native[1]),"borrowed receipt body");
                    Check(c.StateOwned==bool.Parse(fields["owners"][2])&&c.AnimationOwned==bool.Parse(fields["owners"][3]),"native owner transfer");
                    Check(c.PositionY==BitConverter.SingleToUInt32Bits(Float(native[7]))&&c.VelocityY==BitConverter.SingleToUInt32Bits(Float(native[8]))&&
                        c.VelocityX==BitConverter.SingleToUInt32Bits(Float(native[6])),"native borrowed trajectory");
                    Check(MathF.Abs((float)actual.PositionY.ToDouble()-MathF.Max(0,-Float(native[7])))<0.001f,"public borrowed Y");
                    if(c.ActiveTicks>0)
                    {
                        var w=fields["wake1"];
                        Check(c.Element==Parse(native[10])&&c.FallTime==Parse(fields["trip1"][3]),"native AIR/fall clock");
                        Check(c.Mask0==Parse(w[0])&&c.MaskTime0==Parse(w[1])&&c.Mask1==Parse(w[2])&&c.MaskTime1==Parse(w[3]),"native protection");
                        wakeChecks++;
                    }
                    if(c.ActiveTicks==3)
                    {
                        var next=FrameInput.Empty(step.State.Frame);
                        void Bad(SourceBorrowedNormalReceipt bad,string why)=>Reject(()=>simulation.Step(
                            Negative.Fixture(step.State,actual.Id,source with{OwnedRound=source.OwnedRound with{BorrowedNormal=bad}}),next),why);
                        simulation.Step(Negative.Fixture(step.State,actual.Id,source),next);
                        Bad(r with{Cursor=c with{Owner="wrong"}},"foreign state origin");
                        Bad(r with{Cursor=c with{FallTime=c.FallTime+1}},"borrowed clock drift");
                        Bad(r with{Cursor=c with{OriginX=c.OriginX^1}},"borrowed origin drift");
                    }
                }
                var other=step.State.Fighter(actual.Id==0?1:0).SourceActualNeutralHost!;
                bool BorrowWindow(SourceActualNeutralHostState h)=>h.OwnedRound?.BorrowedNormal!=null||
                    h.OwnedRound?.Match?.BorrowHistory?.LastOrDefault() is {} end&&frame-end.ContactFrame-end.Cursor.ActiveTicks<=14;
                if(BorrowWindow(source)||BorrowWindow(other))
                {
                    var w=fields[owner==0?"wake0":"wake1"];
                    var observed=protection.Invoke(prior,new object[]{source,other})!;
                    string[] props=["Mask0","Time0","Mask1","Time1"];
                    for(int k=0;k<props.Length;k++)
                        Check((int)observed.GetType().GetProperty(props[k])!.GetValue(observed)! == Parse(w[k]),"host collision protection "+props[k]);
                }
                if(source.OwnedRound.Match?.BorrowHistory?.LastOrDefault() is {} end&&frame==end.ContactFrame+end.Cursor.ActiveTicks)
                {
                    var next=FrameInput.Empty(step.State.Frame);
                    var m=source.OwnedRound.Match!;
                    simulation.Step(Negative.Fixture(step.State,actual.Id,source),next);
                    var bad=source with{OwnedRound=source.OwnedRound with{Match=m with{
                        BorrowHistory=m.BorrowHistory!.Select(r=>r==end?r with{Cursor=r.Cursor with{FallTime=r.Cursor.FallTime+1}}:r).ToArray()}}};
                    Reject(()=>simulation.Step(Negative.Fixture(step.State,actual.Id,bad),next),"retired borrowed clock");
                }
                if(owner==0&&Path.GetFileName(Path.TrimEndingDirectorySeparator(args[2]))=="observer"&&fields.TryGetValue("snd",out var cue))
                {
                    var calls=cue.Count(v=>v.StartsWith("A:s:7:5:29:"));
                    var emitted=step.Events.Where(e=>e.SourceFighterId==actual.Id&&e.ActualSound is {Group:7,Sample:5,Channel:29,ControllerLine:699}).ToArray();
                    Check(emitted.Length==calls&&emitted.All(e=>e.ActualAux is {Kind:"lowpriority",A:1}),"native slide cue");
                    landingChecks+=calls;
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
Console.WriteLine($"Borrowed normal host: {cases} cases, {frames} ticks, {failed} failures, {wakeChecks} wake masks, {landingChecks} landing cues, {rejects} authority rejections");
int required=args.Length>7?cases:Directory.GetFiles(args[2],"*.gz").Length;
return failed==0&&cases==required&&cases>0?0:1;
