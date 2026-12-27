using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

if (args is ["repeat",var ntImage,var directory,var repeatOutput])
{
    RepeatComparison.Verify(NormalThrowProgram.Link(File.ReadAllBytes(ntImage)),directory,repeatOutput);
    return;
}
if (args is ["normal",var binary,var report,.. var rooms])
{
    NormalComparison.Verify(NormalThrowProgram.Link(File.ReadAllBytes(binary)),report,rooms);
    return;
}
if (args is ["legacy",var tree,var archive])
{
    LegacyProjection.Compare(tree,archive);
    return;
}
RealThrowProgram? program=null;
if (args is ["--image",var image,.. var rest])
{
    program=RealThrowProgram.Link(File.ReadAllBytes(image));
    args=rest;
}
if (program!=null && args is ["dash",var dashWork,var dashReport])
{
    DashComparison.Verify(program,dashWork,dashReport);
    return;
}
if (program!=null && args is ["wakeup",var work])
{
    WakeupComparison.Verify(program,work);
    return;
}
if (args.Length<3 || args[0] is not ("record" or "verify"))
    throw new ArgumentException("record|verify <checkout> <private-output> [case names...]");
bool record=args[0]=="record";
string docs=Path.Combine(args[1],"docs");
var output=Directory.CreateDirectory(args[2]).FullName;
var summaries=new List<object>();
var cases=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(
    Path.Combine(docs,"r19-root-throw-contracts/native/receipt.json"))).GetProperty("cases");
int count=0, compared=0;
foreach(var item in cases.EnumerateObject())
{
    var name=item.Name;
    if (args.Length>3 && !args.Skip(3).Contains(name)) continue;
    var spec=item.Value.GetProperty("inputs");
    if (spec.GetProperty("opponent").GetString()!="mirror") throw new InvalidDataException(name);
    int life=spec.GetProperty("life").GetInt32();
    int seat=spec.GetProperty("seat").GetInt32();
    int length=spec.GetProperty("frames").GetInt32();
    var profile=new RootThrowContract("Aster","Birch",seat==0 ? 1500 : life,seat==0 ? life : 1500,
        name.StartsWith("clock",StringComparison.Ordinal) ? RootThrowOpening.ExtraControlTick : RootThrowOpening.Short,
        name.StartsWith("wide",StringComparison.Ordinal) ? RootThrowView.Wide : RootThrowView.Standard);
    var pads=new InputBits[length,2];
    foreach (var p in spec.GetProperty("pads").EnumerateArray())
        for(int t=p[1].GetInt32();t<=p[2].GetInt32();t++)
            pads[t,p[0].GetInt32()]|=(InputBits)p[3].GetInt32();

    // The simulation consumes only the two unmodified pads. Native facts
    // below are an oracle used after StepExact has committed the tick.
    var native=File.ReadLines(Path.Combine(docs,"r19-root-throw-contracts/native",name+".jsonl"))
        .Select(line=>JsonSerializer.Deserialize<JsonElement[]>(line)!).ToArray();
    var rows=native.Where(r=>r[1].GetString()=="end").ToArray();
    if (rows.Length!=2*length) throw new InvalidDataException(name);
    BattleSession Open(BattleState? state=null) => program==null ?
        SourceRootThrowPair.OpenContract(true,profile,state) : program.Open(true,profile,state);
    var checks=program==null ? null : new LinkedComparison(program,native);
    var continuous=Open();
    var replay=Open();
    var file=Path.Combine(output,name+".jsonl");
    using var writer=record ? new StreamWriter(File.Open(file,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false)) : null;
    using var reader=record ? null : File.OpenText(file);
    using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var hits=new List<int>();
    var damage=new List<int>();
    var releases=new List<int>();
    int ticks=0,body=0;
    for (int t=0;t<length;t++)
    {
        void Check(bool ok,string field)
        {
            if (!ok) throw new InvalidDataException($"{name}/{t} {field}");
        }
        void Numeric(double actual,double want,string field) =>
            Check(Math.Abs(actual-want)<=.0001,$"{field} {actual} vs {want}");
        var pad=new FrameInput(t,pads[t,0],pads[t,1]);
        continuous.StepExact(1,_=>pad);
        var step=continuous.LastCommittedStep!;
        var state=step.State;
        var bytes=BattleCheckpoint.Write(state);
        var sample=new Sample(pad,step.Events.ToArray(),JsonSerializer.Deserialize<JsonElement>(bytes));
        if (record) writer!.WriteLine(JsonSerializer.Serialize(sample));
        else
        {
            var saved=JsonSerializer.Deserialize<Sample>(reader!.ReadLine() ?? throw new EndOfStreamException(name))!;
            Check(saved.Pad==pad,"input");
            replay.StepExact(1,_=>saved.Pad);
            var wire=Encoding.UTF8.GetBytes(saved.State.GetRawText());
            var restored=program==null ? BattleCheckpoint.Read(wire) : program.Restore(wire);
            Check(bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(restored)) &&
                bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.CurrentState)),"checkpoint");
            Check(saved.Events.SequenceEqual(step.Events) && saved.Events.SequenceEqual(replay.LastCommittedStep!.Events),"events");
            replay=Open(restored);
        }
        digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(sample));
        checks?.Compare(step,rows,record ? null : replay.CurrentState,digest);
        ticks++;
        foreach(var ev in step.Events)
        {
            if (ev.Type==BattleEventType.ThrowHit) hits.Add(t);
            if (ev.Type==BattleEventType.ThrowDamage) damage.Add(t);
            if (ev.Type==BattleEventType.ThrowRelease) releases.Add(t);
        }
        var e=state.RootThrow!.Execution;
        for (int i=0;i<2;i++)
        {
            var r=rows[2*t+i];
            var f=state.Fighter(i);
            Check(r[0].GetInt32()==t && r[2].GetInt32()==i && r[28][1].GetInt32()==state.SourceGameTimeBase+t,"clock");
            Check(r[10].GetInt32()==f.Health && r[13].GetInt32()==(int)f.Facing,"life/facing");
            Check(r[22].GetInt32()==(e?.Pause ?? 0),"pause");
            Numeric(f.PositionX.ToDouble(),r[11].GetDouble(),$"x{i}");
            Numeric(f.PositionY.ToDouble(),Math.Max(0,-r[12].GetDouble()),$"height{i}");
            bool victim=e!=null && i!=e.Grab.Issuer;
            Check(r[5].GetInt32()==(victim ? e!.LibrarySeat : i),"library");
            Check(r[18].GetBoolean()==(e?.Pending ?? false),"pending");
            int peer=rows[2*t+1-i][3].GetInt32();
            Check(r[14].GetInt32()==(victim && e!.BoundTo!=null ? peer : -1),"binding");
            int targets=state.SourceTargets?.Count ?? 0;
            Check(r[16].GetArrayLength()==(e?.Grab.Issuer==i ? targets : 0) &&
                r[26].GetArrayLength()==(victim ? targets : 0),"target index");
            if (targets>0)
                Check(victim ? r[26][0][0].GetInt32()==peer : r[16][0].GetInt32()==peer,"target identity");
            if (victim)
            {
                body++;
                Check(r[4].GetInt32()==e!.StateNumber && r[6].GetInt32()==e.Time,"body/time");
                Check(!r[19].GetBoolean(),"receiver controlled before standing");
                if (e.Pending) Check(r[17].GetInt32()==e.Grab.HitId,"HitID");
                Numeric(e.Y,r[12].GetDouble(),"source Y");
                Numeric(e.VelocityY,r[28][4].GetDouble(),"source vy");
                Numeric(e.StateNumber==1406 ? f.VelocityX.ToDouble()*(int)f.Facing : -e.Slide,r[28][3].GetDouble(),"local vx");
                if (e.Payment?.Frame==t)
                {
                    var debit=native.Single(x=>x[1].GetString()=="paid" && x[0].GetInt32()==t)[28];
                    Check(e.Payment.Request==debit[1].GetInt32() && e.Payment.Damage==debit[2].GetInt32(),"payment");
                    Numeric(e.Payment.Defense,debit[11].GetDouble(),"defense");
                }
            }
            else if (e!=null && e.Travel==null)
                Check(r[4].GetInt32()==e.IssuerState && r[6].GetInt32()==e.IssuerTime,"issuer/time");
            else
            {
                Check(f.IsInMove==(r[4].GetInt32()==1500),"action");
                if (f.IsInMove) Check(f.MoveElapsedFrames+1==r[6].GetInt32(),"free move time");
                if (t>0 && rows[2*t+i-2][4].GetInt32()==5120)
                    Check(r[19].GetBoolean() && f.LogicState==FighterLogicState.Standing && f.PositionY==0,"wakeup");
            }
        }
        if (state.Round.IsFinished) break;
    }
    if (reader?.ReadLine()!=null || !hits.SequenceEqual(item.Value.GetProperty("acquire").EnumerateArray().Select(x=>x.GetInt32())) ||
        !damage.SequenceEqual(item.Value.GetProperty("paid").EnumerateArray().Select(x=>x.GetInt32())) || hits.Count!=releases.Count ||
        ticks<length && continuous.CurrentState.RootThrow?.Execution?.StateNumber!=5150)
        throw new InvalidDataException($"{name} event coverage");
    string hash=Convert.ToHexString(digest.GetHashAndReset());
    if (checks==null) summaries.Add(new {name,ticks,body,nativeAfterKo=length-ticks,hits,damage,releases,hash});
    else summaries.Add(new {name,ticks,body,nativeAfterKo=length-ticks,hits,damage,releases,hash,source=checks.Finish(hits.Count)});
    Console.WriteLine($"{name} {ticks} ticks, {body} in execution, {hash}");
    count+=ticks;
    compared+=body;
}
if (args.Length==3 ? summaries.Count!=38 : summaries.Count!=args.Length-3)
    throw new InvalidDataException("Missing requested scenario.");
var result=JsonSerializer.SerializeToUtf8Bytes(new { count, compared, sessions=summaries },new JsonSerializerOptions {WriteIndented=true});
var receipt=Path.Combine(output,"sessions.json");
if (record) File.WriteAllBytes(receipt,result);
else if (!File.ReadAllBytes(receipt).AsSpan().SequenceEqual(result)) throw new InvalidDataException("Cross-process digest mismatch.");
Console.WriteLine($"{args[0]} {summaries.Count} matches {count} ticks");
internal sealed record Sample(FrameInput Pad,BattleEvent[] Events,JsonElement State);
