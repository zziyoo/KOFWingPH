using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// The legacy reader checks the F3 wire byte-for-byte. Also consume the same
// archived pads under F4, comparing the shared observable projection only.
internal static class LegacyProjection
{
    internal static void Compare(string checkout,string archive)
    {
        string docs=Path.Combine(checkout,"docs","r19-root-throw-live");
        var groups=File.ReadLines(Path.Combine(docs,"live.jsonl"))
            .Select(line=>JsonSerializer.Deserialize<JsonElement[]>(line)!).GroupBy(r=>r[0].GetString()!).ToArray();
        int total=0;
        foreach(var group in groups)
        {
            using var lines=File.OpenText(Path.Combine(archive,group.Key+".jsonl"));
            BattleSession? live=null;
            RootThrowContract? config=null;
            int count=0;
            foreach(var expected in group)
            {
                var r=JsonSerializer.Deserialize<JsonElement>(lines.ReadLine() ?? throw new EndOfStreamException());
                var pad=r.GetProperty("Input").Deserialize<FrameInput>();
                var bytes=Encoding.UTF8.GetBytes(r.GetProperty("State").GetRawText());
                if (expected[1].GetInt32()!=count++ || Convert.ToHexString(SHA256.HashData(bytes))!=expected[^1].GetString())
                    throw new InvalidDataException("F3 archive changed.");
                var old=BattleCheckpoint.Read(bytes);
                var round=old.RootThrow!;
                config??=new("Aster","Birch",round.LeftLife,round.RightLife);
                live??=SourceRootThrowPair.OpenContract(true,config);
                live.StepExact(1,_=>pad);
                var s=live.CurrentState;
                var now=s.RootThrow!;
                var body=now.Execution is {} e ? e with { Slide=0, Travel=null, FloorEdge=null } : null;
                if (s.Frame!=old.Frame || s.Round!=old.Round || s.SourceGameTimeBase!=old.SourceGameTimeBase ||
                    now.Captures!=round.Captures || now.Issuer!=round.Issuer || body!=round.Execution ||
                    !(s.SourceTargets ?? []).SequenceEqual(old.SourceTargets ?? []) ||
                    !(s.SourceTargetedBy ?? []).SequenceEqual(old.SourceTargetedBy ?? []) ||
                    !live.LastCommittedStep!.Events.SequenceEqual(r.GetProperty("Events").Deserialize<BattleEvent[]>()!) ||
                    s.Fighters.Any(f=>f.PositionX!=old.Fighter(f.Id).PositionX ||
                        f.PositionY!=old.Fighter(f.Id).PositionY || f.Facing!=old.Fighter(f.Id).Facing ||
                        f.Health!=old.Fighter(f.Id).Health))
                    throw new InvalidDataException($"Shared projection {group.Key}/{pad.Frame}");
                var saved=BattleCheckpoint.Write(s);
                live=SourceRootThrowPair.OpenContract(true,config,BattleCheckpoint.Read(saved));
            }
            if (lines.ReadLine()!=null) throw new InvalidDataException(group.Key);
            Console.WriteLine($"{group.Key} {count}");
            total+=count;
        }
        if (groups.Length!=14 || total!=5584) throw new InvalidDataException("Incomplete F3 archive.");
        Console.WriteLine($"legacy projection {groups.Length} matches {total} ticks");
    }
}
