using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;

if(args.Length is <5 or >6)throw new ArgumentException("InputCheck DETECTOR COMMAND OPENING PHYSICAL KERNEL [NATIVE_DIR]");
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static void Check(bool b,string m){if(!b)throw new InvalidDataException(m);}
var det=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);var physical=File.ReadAllBytes(args[3]);
var detector=SourceOrderedDetectorProgram.Parse(det,Hash(det),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(body,Hash(body),detector);
var clock=SourceOpeningPhysicalCommandClock.Parse(physical,Hash(physical),detector,opening);
using var fixture=JsonDocument.Parse(File.ReadAllBytes(args[4]));
Check(fixture.RootElement.GetProperty("program").GetString()==clock.Fingerprint,"Foreign native fixture.");
int ticks=0,replays=0,paths=0;
var reached=new HashSet<string>(StringComparer.Ordinal);
foreach(var path in fixture.RootElement.GetProperty("paths").EnumerateArray()){
    string label=path.GetProperty("label").GetString()!;
    var inputs=path.GetProperty("samples").EnumerateArray().ToArray();
    var expected=path.GetProperty("active").EnumerateArray().ToArray();
    Check(inputs.Length==expected.Length,"Incomplete fixture.");
    var state=clock.Empty(inputs[0][1].GetInt32()==1?0:1);
    for(int t=0;t<inputs.Length;t++){
        var sample=InputAdapter.Sample(inputs[t][0].GetInt32(),inputs[t][1].GetInt32());
        var old=JsonSerializer.Serialize(state);
        var next=clock.Sample(state,sample);
        var observed=clock.Active(next).ToHashSet(StringComparer.Ordinal);
        var wanted=expected[t].EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.Ordinal);
        Check(observed.SetEquals(wanted),$"{label} tick {t}: missing {string.Join(',',wanted.Except(observed))} extra {string.Join(',',observed.Except(wanted))}");
        var replay=clock.Sample(JsonSerializer.Deserialize<SourceOpeningPhysicalState>(old)!,sample);
        Check(JsonSerializer.Serialize(next)==JsonSerializer.Serialize(replay)&&JsonSerializer.Serialize(state)==old,"Physical checkpoint mutation.");
        state=next;ticks++;replays++;reached.UnionWith(observed);
    }
    paths++;
}
Check(paths==226&&ticks==11158&&replays==ticks&&reached.SetEquals(clock.Names),"Complete physical source coverage.");
int rejected=0;
void Reject(Action fn){try{fn();}catch(ArgumentException){rejected++;return;}catch(InvalidOperationException){rejected++;return;}throw new InvalidDataException("Unsupported physical session accepted");}
var altered=physical.Concat(new byte[]{32}).ToArray();
Reject(()=>SourceOpeningPhysicalCommandClock.Parse(altered,Hash(altered),detector,opening));
Reject(()=>clock.Sample(clock.Empty(0),new(InputBits.Taunt,1)));
Reject(()=>clock.Sample(clock.Empty(0),new(InputBits.None,0)));
var badClock=clock.Empty(0) with {Samples=1};
Reject(()=>clock.Validate(badClock));
SourceOrderedOpeningInputSession Make()=>new(opening,new SourceOrderedActorQueue(detector,56,new Dictionary<int,int>{{0,10},{1,11}},new[]{0}),clock);
var session=Make();
SourceOpeningBodyFacts Facts(string[]? names=null)=>new(0,1,190,"S","I",true,true,1000,1000,-40,190,1,"I",1500,40,names??[]);
Dictionary<int,SourceOpeningPhysicalSample> Levels(InputBits b)=>new(){{0,new(b,1)}};
void Step(SourceOrderedOpeningInputSession host,SourceOrderedActor a,bool inject=false,bool bypass=false,bool lateFailure=false)
{
    if(a.Seat!=0)return;
    if(a.Slot==0){
        var bank=host.RootBank(0);host.CreateFromRoot(a.Id,new(0,0,1,0,true,false,-40,0,1,bank.Vars,bank.Floats,-160));
        host.Queue.Negative(a.Id);host.CompleteRoot(a.Id,host.RootBank(0));
    }else if(a.Source==30000){
        host.Queue.Negative(a.Id);
        if(bypass)host.Queue.DetectorBody(a.Id,0,Array.Empty<string>());
        else host.DetectorBody(a.Id,0);
    }else if(opening.OwnsBody(a.Source)){
        if(a.Key0)host.Queue.Negative(a.Id);
        host.RunBody(a.Id,Facts(inject&&a.Source==7600?new[]{"start"}:null));
        if(lateFailure&&a.Source==99999)throw new InvalidOperationException("late actor callback failure");
    }
}
string Snapshot()=>JsonSerializer.Serialize(session.Capture());
string initial=Snapshot();
Reject(()=>session.Execute(new Dictionary<int,SourceOpeningPhysicalSample>{{1,new(InputBits.None,1)}},(h,a)=>Step(h,a)));
Reject(()=>session.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a,inject:true)));
Check(Snapshot()==initial,"injected named truth altered the session");
Reject(()=>session.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a,bypass:true)));
Check(Snapshot()==initial,"raw detector bypass altered the session");
Reject(()=>session.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a,lateFailure:true)));
Check(Snapshot()==initial,"late body failure did not restore clocks and queue");
Reject(()=>session.NamedForCurrent(10));
session.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a));
var born=session.Capture();Check(born.Inputs.Where(x=>x.ActorId!=10).All(x=>x.State.Samples==0)&&born.Inputs.Single(x=>x.ActorId==10).State.Samples==1,"newborn clocks sampled too early");
string first=Snapshot();
var badAge=born with {Inputs=born.Inputs.Select(a=>a.ActorId==10?a with {FirstSampleTick=1}:a).ToArray()};
Reject(()=>session.Restore(badAge));
Check(Snapshot()==first,"stale actor clock restore altered state");
session.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a));
var second=session.Capture();
Check(second.Inputs.Where(x=>x.ActorId!=10).All(x=>x.State.Samples==1),"existing Helpers did not receive exactly one sample");
var mirror=Make();mirror.Restore(born);mirror.Execute(Levels(InputBits.LightKick),(h,a)=>Step(h,a));
Check(JsonSerializer.Serialize(second)==JsonSerializer.Serialize(mirror.Capture()),"fresh child restore divergence");
Check(rejected==10,"physical refusal count");
Console.WriteLine(JsonSerializer.Serialize(new{paths,ticks,replays,reached=reached.Count,rejected}));

if(args.Length==6)NativePhysicalCheck.Run(detector,opening,clock,args[5],idleTail:true);

static class InputAdapter
{
    public static SourceOpeningPhysicalSample Sample(int native,int facing)
    {
        if(native<0||(native&~2047)!=0)throw new ArgumentException("Unproved native input bits.");
        InputBits[] bits=[InputBits.Up,InputBits.Down,InputBits.Left,InputBits.Right,InputBits.LightKick,InputBits.HeavyKick,InputBits.SourceC,
            InputBits.LightPunch,InputBits.HeavyPunch,InputBits.SourceZ,InputBits.Start];
        InputBits held=0;for(int i=0;i<bits.Length;i++)if((native&(1<<i))!=0)held|=bits[i];
        return new(held,facing);
    }
}
