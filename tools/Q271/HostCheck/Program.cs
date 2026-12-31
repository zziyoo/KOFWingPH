using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;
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
var bodyPath=Environment.GetEnvironmentVariable("Q274_BODY");
var body=bodyPath==null?null:File.ReadAllBytes(bodyPath);
var admittedPackage=Environment.GetEnvironmentVariable("Q287_PACKAGE");
const string issuer="1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4";
const string recipient="f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2";
SourceActualNeutralProgram Load()=>admittedPackage!=null?SourceAdmittedMixedRouteProgram.Load(admittedPackage,issuer,recipient):body==null?bundle.LoadBorrowed(exchange,attack,receiver,borrowed,globals):
    bundle.LoadGenericBorrowed(exchange,attack,receiver,borrowed,globals,body);
var prior=Load();
var stage=new StageDefinition(-160,160,0,0);
int cases=0,frames=0,failed=0,wakeChecks=0,landingChecks=0,rejects=0,genericTicks=0,genericReturns=0;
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
if(body!=null)
{
    Reject(()=>bundle.LoadGenericBorrowed(exchange,attack,receiver,borrowed,globals,Changed(body)),"tampered generic body");
    var wrong=Environment.GetEnvironmentVariable("Q274_WRONG_BODY");
    if(wrong!=null)Reject(()=>bundle.LoadGenericBorrowed(exchange,attack,receiver,borrowed,globals,File.ReadAllBytes(wrong)),"different proven role body");
}
if(admittedPackage!=null)
{
    Reject(()=>SourceAdmittedMixedRouteProgram.Load(admittedPackage,recipient,issuer),"reversed semantic owners");
    Reject(()=>SourceAdmittedMixedRouteProgram.Load(admittedPackage,issuer,issuer),"substituted receiver");
    var temp=Directory.CreateTempSubdirectory("mixed-admission-");
    try
    {
        foreach(var file in Directory.GetFiles(admittedPackage))File.Copy(file,Path.Combine(temp.FullName,Path.GetFileName(file)));
        var manifest=Path.Combine(temp.FullName,"manifest.json");
        var original=File.ReadAllBytes(manifest);
        File.WriteAllBytes(manifest,Changed(original));
        Reject(()=>SourceAdmittedMixedRouteProgram.Load(temp.FullName,issuer,recipient),"tampered pair manifest");
        File.WriteAllBytes(manifest,original);
        var bodyFile=Path.Combine(temp.FullName,"body.json");
        File.WriteAllBytes(bodyFile,Changed(File.ReadAllBytes(bodyFile)));
        Reject(()=>SourceAdmittedMixedRouteProgram.Load(temp.FullName,issuer,recipient),"tampered pair member");
        Reject(()=>SourceAdmittedRouteProgram.Load(admittedPackage),"old Terry loader accepts pair package");
    }
    finally{temp.Delete(true);}
}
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

// Only versioned authority metadata is normalized for the differential.
// All other checkpoint fields (including ledgers, masks, timers, RNG) remain.
static JsonNode RemoveGenericAuthority(BattleState state,bool genericVersion=true)
{
    const string old="EF1AF45BBFCB71790D8331B99DB10216806B7E5B400DC93D7D92A64D952B7665";
    const string generic="373D3B88AF0DD7C96753998DCBB189D92A359A758D33E8B837C0938793ABE5DA";
    var node=JsonNode.Parse(BattleCheckpoint.Write(state))!;
    Check(node["RootSchema"]!.GetValue<string>()==(genericVersion?"Q274/C/MixedBorrowedBody":"Q271/C/MixedBorrowedNormal"),"root schema");
    node["RootSchema"]="Q271/C/MixedBorrowedNormal";
    void NormalizeReceipt(JsonNode receipt)
    {
        var cursor=receipt["Cursor"]!.AsObject();
        string identity=cursor["Owner"]!.GetValue<string>();
        Check(identity.EndsWith(":"+generic,StringComparison.Ordinal),"generic receiver identity");
        cursor["Owner"]=identity[..^(generic.Length+1)];
        Check(cursor.Remove("Body"),"missing versioned body cursor");
    }
    foreach(var f in node["Fighters"]!.AsArray())
    {
        var round=f!["State"]!["SourceActualNeutralHost"]!["OwnedRound"]!;
        // PairDigest hashes the full owning pair, including the new fields.
        // It was already validated by each simulation/checkpoint read.
        round["PairDigest"]="";
        var match=round["Match"]!;
        if(!genericVersion)continue;
        Check(match["BorrowOwner"]!.GetValue<string>()==generic,"generic match identity");
        match["BorrowOwner"]=old;
        if(round["BorrowedNormal"] is {} current)NormalizeReceipt(current);
        if(match["BorrowHistory"] is JsonArray history)
            foreach(var receipt in history)NormalizeReceipt(receipt!);
        foreach(var contact in match["Normals"]!["Contacts"]!.AsArray())contact!.AsObject().Remove("BorrowOrigin");
    }
    return node;
}

static string FirstDiff(JsonNode? left,JsonNode? right,string path="$")
{
    if(JsonNode.DeepEquals(left,right))return "";
    if(left is JsonObject l&&right is JsonObject r)
    {
        foreach(string key in l.Select(k=>k.Key).Union(r.Select(k=>k.Key)))
        {
            if(!l.ContainsKey(key)||!r.ContainsKey(key))return path+"."+key+" missing field";
            string result=FirstDiff(l[key],r[key],path+"."+key);
            if(result.Length!=0)return result;
        }
    }
    else if(left is JsonArray a&&right is JsonArray b)
    {
        if(a.Count!=b.Count)return path+" length";
        for(int i=0;i<a.Count;i++){string result=FirstDiff(a[i],b[i],path+"["+i+"]");if(result.Length!=0)return result;}
    }
    return path+" "+left?.ToJsonString()+" != "+right?.ToJsonString();
}

foreach(string path in Directory.GetFiles(args[2],"*.gz").Order())
{
    string label=Path.GetFileNameWithoutExtension(path);
    if(args.Length>7&&!args.Skip(7).Any(label.Contains))continue;
    string[] key=label.Split('-');
    int zeroSeat=Parse(key[1]),gap=Parse(key[2]);
    var simulation=admittedPackage==null?BattleSimulation.ForMixedOwnedBattle(prior,zeroSeat,stage):
        BattleSimulation.ForAdmittedMixedRoute(admittedPackage,issuer,recipient,zeroSeat,stage);
    var replay=BattleSimulation.ForMixedOwnedBattle(Load(),zeroSeat,stage);
    var legacy=BattleSimulation.ForMixedOwnedBattle(bundle.LoadSweep(exchange,attack,receiver),zeroSeat,stage);
    var session=new BattleSession(simulation.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),simulation:simulation);
    int frame=0;long previousDraws=0;
    Reject(()=>legacy.Step(session.CurrentState,FrameInput.Empty(0)),"old entry accepts sweep authority");
    BattleSession? twin=null;
    if(body!=null)
    {
        var oldEndpoint=BattleSimulation.ForMixedOwnedBattle(bundle.LoadBorrowed(exchange,attack,receiver,borrowed,globals),zeroSeat,stage);
        Reject(()=>oldEndpoint.Step(session.CurrentState,FrameInput.Empty(0)),"legacy borrower accepts generic session");
        Reject(()=>simulation.Step(oldEndpoint.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),FrameInput.Empty(0)),"generic borrower accepts legacy session");
        if(Environment.GetEnvironmentVariable("Q274_TWIN")=="1")
            twin=new BattleSession(oldEndpoint.CreateOwnedBattleStart(-(gap/2),gap-gap/2,1),simulation:oldEndpoint);
    }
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
            if(twin!=null)
            {
                twin.StepExact(1,_=>input);
                var otherStep=twin.LastCommittedStep!;
                var normalized=RemoveGenericAuthority(step.State);
                var legacyNode=RemoveGenericAuthority(otherStep.State,false);
                var difference=FirstDiff(normalized,legacyNode);
                Check(difference.Length==0,"legacy/new complete checkpoint projection "+difference);
                Check(step.Events.SequenceEqual(otherStep.Events),"legacy/new exact events");
            }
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
                    Check((c.Body!=null)==(body!=null),"generic execution cursor absent or leaked to legacy");
                    if(c.Body is {} bc)
                    {
                        if(!bc.Returned)genericTicks++;
                        if(bc.Returned&&c.Time==1)genericReturns++;
                        Check(bc.Ticks==c.BorrowedTicks&&bc.Returned==c.StateOwned&&
                            (bc.Returned?bc.State==5120:bc.State==c.State&&bc.Time==c.Time&&bc.Element==c.Element),
                            "borrowed body projection/terminal ownership");
                    }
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
                        if(c.Body is {} b0)
                        {
                            Bad(r with{Cursor=c with{Body=null}},"missing generic receipt");
                            Bad(r with{Cursor=c with{Body=b0 with{Ticks=b0.Ticks+1}}},"generic body clock drift");
                            Bad(r with{Cursor=c with{Body=b0 with{AnimationOwner="receiver"}}},"generic AIR owner drift");
                            var attacker=step.State.Fighter(actual.Id==0?1:0);
                            var attackerHost=attacker.SourceActualNeutralHost!;
                            var attackerRound=attackerHost.OwnedRound!;
                            var attackerMatch=attackerRound.Match!;
                            var bank=attackerMatch.Normals!;
                            var contact=bank.Contacts.LastOrDefault();
                            Check(contact.BorrowOrigin is {} origin&&origin.X==c.OriginX&&origin.Facing==c.Facing&&
                                origin.Animation==c.OriginAnimation&&origin.Entry==b0.State,"directed contact origin unavailable");
                            var forged=contact with{BorrowOrigin=contact.BorrowOrigin! with{X=c.OriginX^1}};
                            var badBank=bank with{Contacts=bank.Contacts.Select(v=>v==contact?forged:v).ToArray()};
                            var badAttacker=attackerHost with{OwnedRound=attackerRound with{Match=attackerMatch with{Normals=badBank}}};
                            Reject(()=>simulation.Step(Negative.Fixture(step.State,attacker.Id,badAttacker),next),"directed contact origin drift");
                        }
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
                    if(end.Cursor.Body is {} retired)
                    {
                        var altered=source with{OwnedRound=source.OwnedRound with{Match=m with{
                            BorrowHistory=m.BorrowHistory!.Select(r=>r==end?r with{Cursor=r.Cursor with{Body=retired with{ReturnControl=1}}}:r).ToArray()}}};
                        Reject(()=>simulation.Step(Negative.Fixture(step.State,actual.Id,altered),next),"retired generic terminal mutation");
                    }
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
if(body!=null)Console.WriteLine($"Generic body: {genericTicks} foreign-state samples, {genericReturns} explicit common return boundaries; twin projection={Environment.GetEnvironmentVariable("Q274_TWIN")=="1"}");
Console.WriteLine($"Borrowed normal host: {cases} cases, {frames} ticks, {failed} failures, {wakeChecks} wake masks, {landingChecks} landing cues, {rejects} authority rejections");
int required=args.Length>7?cases:Directory.GetFiles(args[2],"*.gz").Length;
return failed==0&&cases==required&&cases>0?0:1;
