using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var bankBytes=File.ReadAllBytes(args[0]);var bank=SourceCommandBank.Parse(bankBytes,Hash(bankBytes));
var wire=File.ReadAllBytes(args[1]);var plan=SourceOrderedNegative.Parse(wire,Hash(wire),bank);
var frames=JsonSerializer.Deserialize<NativeFrame[]>(File.ReadAllBytes(args[2]),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
var clock=bank.Begin();var misses=new Dictionary<string,int>();int admitted=0,refused=0,checkedWrites=0,cmdMiss=0,restores=0,nonzero=0,postMissing=0,rngCases=0;
bool allFirstDraw=args.Contains("--all-first-draw");
int until=args.FirstOrDefault(x=>x.StartsWith("--until=")) is {} end?int.Parse(end[8..]):660;
SourceRandomState DrawBucket(int n){int target=checked(n*(int.MaxValue/1000+1)+1);int seed=(int)((long)target*1407677000L%int.MaxValue);var state=SourceRandomState.Begin(seed);var test=new SourceRandomFrame(state);if(test.Next()!=n)throw new Exception("RNG bucket mapping");return state;}
foreach(var frame in frames)
{
 clock=bank.Step(clock,new((SourceCommandKeys)frame.Held,frame.Facing));
 if(frame.Tick<600||frame.Tick>until)continue;
 if(!frame.Contexts.TryGetValue(-3,out var pre)||!frame.Contexts.TryGetValue(-2,out var second)||pre.Integers["hitpausetime"]>0)continue;
 if(!bank.ActiveNames(clock).ToHashSet(StringComparer.Ordinal).SetEquals(pre.Active)){cmdMiss++;continue;}
 if(pre.PostVars is not {Length:60}||second.PostVars is not {Length:60}){postMissing++;continue;}
 var facts=new SourceRouteFacts(pre.Integers,pre.Floats,pre.Strings,false,true,true,false);
 var result=plan.Run(bank,clock,facts,allFirstDraw?DrawBucket(0):null);
 if(allFirstDraw&&result.Status==SourceRouteStatus.None&&result.Random?.Draws==1)
 {
    for(int d=0;d<1000;d++)
    {
        var sample=plan.Run(bank,clock,facts,DrawBucket(d));
        if(sample.Status!=result.Status||sample.Random?.Draws!=1||!sample.VariableWrites.SequenceEqual(result.VariableWrites)||
           !sample.PhaseWrites[-3].SequenceEqual(result.PhaseWrites[-3])||!sample.PhaseWrites[-2].SequenceEqual(result.PhaseWrites[-2]))
            throw new Exception($"Unproved RNG-independent variable outcome at {frame.Tick}, bucket {d}");
        rngCases++;
    }
 }
 if(result.Status==SourceRouteStatus.Refused){refused++;string reason=$"{result.RefusedPhase}/{result.RefusedLine}: {result.Reason}";misses[reason]=misses.GetValueOrDefault(reason)+1;continue;}
 if(result.Status!=SourceRouteStatus.None)throw new Exception("Unexpected status");
 for(int i=0;i<60;i++)
 {
    int before=pre.Integers[$"var({i})"],actual=second.PostVars[i];
    int phase3=result.PhaseWrites[-3].GetValueOrDefault(i,before);
    if(pre.PostVars[i]!=phase3||second.Integers[$"var({i})"]!=phase3)throw new Exception($"-3 boundary mismatch {frame.Tick} var({i})");
    int computed=result.VariableWrites.GetValueOrDefault(i,before);
    if(actual!=computed)throw new Exception($"Actual phase variable mismatch {frame.Tick} var({i}) native {actual} vs {computed}");
    checkedWrites++;
    if(actual!=before){nonzero++;Console.WriteLine($"actual phase write {frame.Tick} var({i}) {before}->{actual}");}
 }
 admitted++;
 if(admitted%7==0){var saved=JsonSerializer.Deserialize<SourceCommandBankCursor>(JsonSerializer.Serialize(clock))!;var re=plan.Run(bank,saved,facts,allFirstDraw?DrawBucket(0):null);if(!re.VariableWrites.SequenceEqual(result.VariableWrites))throw new Exception("Negative restoration mismatch");restores++;}
}
Console.WriteLine($"actual contexts admitted={admitted} refused={refused} var comparisons={checkedWrites} changed={nonzero} restores={restores} CMD mismatch={cmdMiss} missing tail={postMissing} all possible first draw comparisons={rngCases}");
foreach(var r in misses.OrderByDescending(x=>x.Value))Console.WriteLine($"{r.Key} x{r.Value}");
if(cmdMiss!=0)throw new Exception("Physical CMD sample mismatch");
record NativeFrame(int Tick,int Held,int Facing,bool Own,Dictionary<int,NativeContext> Contexts);
record NativeContext(Dictionary<string,int> Integers,Dictionary<string,float> Floats,Dictionary<string,string> Strings,string[] Active,int[]? PostVars);
