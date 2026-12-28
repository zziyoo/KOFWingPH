using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
if(args.Length is <3 or >5)throw new ArgumentException("OpeningBodiesCheck DETECTOR COMMAND BODIES [NATIVE_DIR [PRIOR_DIR]]");
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static void Check(bool b,string m){if(!b)throw new InvalidDataException(m);}
var bytes=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var source=File.ReadAllBytes(args[2]);
var detector=SourceOrderedDetectorProgram.Parse(bytes,Hash(bytes),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(source,Hash(source),detector);
SourceOrderedOpeningBodySession Make(int cap=56)=>new(opening,new SourceOrderedActorQueue(detector,cap,new Dictionary<int,int>{{0,10},{1,11}},new[]{0}));
int bodies=0,births=0,retired=0,replayed=0,refused=0;
var session=Make();int[] root=new int[60];float[] rootFloat=new float[40];
void Reject(Action fn){try{fn();}catch(ArgumentException){refused++;return;}catch(InvalidOperationException){refused++;return;}throw new InvalidDataException("unproved opening accepted");}
for(int t=0;t<11;t++)
{
    // Independent caller supplies the already-owned root body boundary;
    // no native actor IDs, effects, menu bank output or retirement injected.
    var before=JsonSerializer.Serialize(session.Capture());
    int phase=t==0?0:1;
    var frame=session.Execute((host,a)=>{
        if(a.Seat!=0)return;
        if(a.Slot==0){
            var bank=host.RootBank(0);
            var f=new SourceOpeningRootBoundary(0,phase,1,0,true,false,-40,0,1,bank.Vars,bank.Floats);
            births+=host.CreateFromRoot(a.Id,f).Count;
            host.Queue.Negative(a.Id);
            bank=host.RootBank(0);
            bank.Vars[59]=host.Queue.Root(0).Var59;
            host.CompleteRoot(a.Id,bank);
        }else if(a.Source==30000){
            host.Queue.Negative(a.Id);
            host.Queue.DetectorBody(a.Id,phase,t==4?new[]{"a","AI"}:Array.Empty<string>());
        }else if(opening.OwnsBody(a.Source)){
            if(a.Key0)host.Queue.Negative(a.Id);
            var b=host.RunBody(a.Id,new SourceOpeningBodyFacts(phase,1,190,"S","I",true,true,1000,1000,-40,190,1,"I",1500,40,
                t==7&&opening.NamedCommands(a.Source).Contains("start")?new[]{"start"}:Array.Empty<string>()));
            bodies++;if(b.DestroyRequested)retired++;
        }
    });
    if(t<7)Check(session.Queue.Count(0,7600)==1,"menu retired before Start");
    if(t==7)Check(session.Queue.Count(0,7600)==0,"actual Start did not retire menu");
    if(t==8)Check(session.Queue.Count(0,7510)==1,"selected mode birth not generated");
    if(t>=1)Check(session.Queue.Count(0,9900)==1,"reserve did not observe configured provider");
    var snap=JsonSerializer.Serialize(session.Capture());var other=Make();other.Restore(JsonSerializer.Deserialize<SourceOpeningSessionSnapshot>(snap)!);
    Check(JsonSerializer.Serialize(other.Capture())==snap,"latest source body checkpoint");session=other;replayed++;
}
Check(births==5&&retired==1&&replayed==11&&session.Queue.Root(0).Var59==-1,"source-owned opening aggregate");
Check(session.RootBank(0).Vars[9]==1&&session.RootBank(0).Vars[56]==6&&session.RootBank(0).Vars[57]==6,"helper root writes");
var checkpoint=JsonSerializer.Serialize(session.Capture());
Reject(()=>session.Execute((host,a)=>{if(a.Seat==0&&a.Slot==0)throw new ArgumentException("source failure");}));
Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"failed body changed queue/state");
// Reject a checkpoint with an unlinked active body or invalid persistence site.
var good=session.Capture();
var noBody=good with {Bodies=good.Bodies.Where(b=>b.Source!=40000).ToArray()};
Reject(()=>session.Restore(noBody));
Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"failed restore changed state");
var invalidSpent=good with {Bodies=good.Bodies.Select(b=>b.Source==40000?b with {Spent=[0]}:b).ToArray()};
Reject(()=>session.Restore(invalidSpent));
Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"failed persistence restore changed state");
Reject(()=>session.Restore(good with {Program=new string('0',64)}));
Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"failed pin restore changed state");
// Transaction failure after a real source body has written, rather than before any work.
bool wrote=false;
Reject(()=>session.Execute((host,a)=>{
    if(a.Seat!=0)return;
    if(a.Slot==0){
        var b=host.RootBank(0);
        host.CreateFromRoot(a.Id,new SourceOpeningRootBoundary(0,1,1,0,true,false,-40,0,1,b.Vars,b.Floats));
        host.Queue.Negative(a.Id);
        b=host.RootBank(0);host.CompleteRoot(a.Id,b);
    }else if(a.Source==40000){
        if(a.Key0)host.Queue.Negative(a.Id);
        host.RunBody(a.Id,new SourceOpeningBodyFacts(1,1,190,"S","I",true,true,1000,1000,-40,190,1,"I",1500,40,Array.Empty<string>()));
        wrote=true;
        throw new ArgumentException("forced later failure");
    }
}));
Check(wrote&&JsonSerializer.Serialize(session.Capture())==checkpoint,"body and queue must roll back after a write");
Console.WriteLine(JsonSerializer.Serialize(new{bodies,births,retired,replayed,refused}));

if(args.Length==5){
    var original=Directory.GetFiles(args[4],"*.log").Order(StringComparer.Ordinal).ToArray();
    IEnumerable<string> Evidence(string path)=>File.ReadLines(path).Where(l=>l.StartsWith("Q142",StringComparison.Ordinal)||l.StartsWith("Q143",StringComparison.Ordinal));
    Check(original.Length==8,"Expected frozen Q143 corpus");
    foreach(var path in original)Check(Evidence(path).SequenceEqual(Evidence(Path.Combine(args[3],Path.GetFileName(path)))),"Prior native evidence changed "+Path.GetFileName(path));
    Console.WriteLine("8 Q142/Q143 route projections unchanged");
}
if(args.Length>=4)NativeBodiesCheck.Run(detector,opening,args[3]);
