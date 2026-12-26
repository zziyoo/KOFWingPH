using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Separate processes record and replay live sessions. Full checkpoints stay
// in the local output directory. Published rows only carry digests.
if (args.Length!=3 || args[0] is not ("record" or "verify"))
    throw new ArgumentException("record|verify <checkout> <local-directory>");
bool record=args[0]=="record";
var docs=Path.Combine(args[1],"docs");
var output=Path.GetFullPath(args[2]);
if (record) Directory.CreateDirectory(output);
var reference=JsonSerializer.Deserialize<JsonElement>(
    File.ReadAllBytes(Path.Combine(docs,"r19-root-throw-1500","receipt.json"))).GetProperty("cases");
var groups=File.ReadLines(Path.Combine(docs,"r19-root-throw-live","live.jsonl"))
    .Select(line=>JsonSerializer.Deserialize<JsonElement[]>(line)!)
    .GroupBy(r=>r[0].GetString()!).ToArray();
if (groups.Length!=14) throw new InvalidDataException("Expected all live cases.");
int total=0;
foreach(var group in groups)
{
    var expected=group.ToArray();
    var key=group.Key;
    var inputs=reference.GetProperty(key).GetProperty("inputs");
    int seat=inputs.GetProperty("seat").GetInt32();
    int life=inputs.TryGetProperty("life",out var hp) ? hp.GetInt32() :
        inputs.GetProperty("low").GetBoolean() ? 200 : 1500;
    BattleSession Start(BattleState? state=null) =>
        SourceRootThrowPair.OpenLive(true,seat==0 ? 1500 : life, seat==0 ? life : 1500,state);

    var pads=new InputBits[expected.Length,2];
    foreach (var row in inputs.GetProperty("pads").EnumerateArray())
        for (int t=row[1].GetInt32(); t<=row[2].GetInt32(); t++)
            pads[t,row[0].GetInt32()]|=(InputBits)row[3].GetInt32();

    var path=Path.Combine(output,key+".jsonl");
    using var writer=record ? new StreamWriter(File.Open(path,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false)) : null;
    using var reader=record ? null : File.OpenText(path);
    var session=Start();
    var continuous=Start();
    for (int t=0;t<expected.Length;t++)
    {
        var fresh=new FrameInput(t,pads[t,0],pads[t,1]);
        var saved=record ? null : JsonSerializer.Deserialize<Sample>(reader!.ReadLine() ??
            throw new EndOfStreamException(key)) ?? throw new InvalidDataException(key);
        if (saved!=null && saved.Input!=fresh) throw new InvalidDataException($"Pad {key}/{t}");
        session.StepExact(1,_=>saved?.Input ?? fresh);
        var current=session.LastCommittedStep!;
        var bytes=BattleCheckpoint.Write(current.State);
        if (expected[t][1].GetInt32()!=t || Convert.ToHexString(SHA256.HashData(bytes))!=expected[t][^1].GetString())
            throw new InvalidDataException($"Checkpoint {key}/{t}");
        if (record)
        {
            writer!.WriteLine(JsonSerializer.Serialize(new Sample(fresh,current.Events.ToArray(),
                JsonSerializer.Deserialize<JsonElement>(bytes))));
        }
        else
        {
            continuous.StepExact(1,_=>saved!.Input);
            var loaded=BattleCheckpoint.Read(Encoding.UTF8.GetBytes(saved!.State.GetRawText()));
            if (!bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(loaded)) ||
                !bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(continuous.CurrentState)) ||
                !current.Events.SequenceEqual(saved.Events) ||
                !continuous.LastCommittedStep!.Events.SequenceEqual(saved.Events))
                throw new InvalidDataException($"Restore {key}/{t}");
            session=Start(loaded);
        }
    }
    if (reader?.ReadLine()!=null) throw new InvalidDataException($"Unexpected suffix {key}");
    total+=expected.Length;
    Console.WriteLine($"{key} {expected.Length}");
}
Console.WriteLine($"{args[0]} {groups.Length} sessions {total} ticks");

internal sealed record Sample(FrameInput Input,BattleEvent[] Events,JsonElement State);
