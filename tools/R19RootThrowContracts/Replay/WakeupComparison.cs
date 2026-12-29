using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class WakeupComparison
{
    public static void Verify(RealThrowProgram program,string work)
    {
        int ticks=0, hits=0, slotTicks=0;
        var repeats=new HashSet<int>();
        for (int seat=0;seat<2;seat++)
        for (int edge=370;edge<=388;edge++)
        {
            string name=$"walk-st-{edge}-{seat}-0";
            var room=Path.Combine(work,name);
            var tape=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(room,"input.json")));
            var inputs=tape.GetProperty("inputs");
            int length=tape.GetProperty("frames").GetInt32();
            var trace=File.ReadLines(Path.Combine(room,"trace.jsonl"))
                .Select(line=>JsonSerializer.Deserialize<JsonElement[]>(line)!).ToArray();
            var ends=trace.Where(r=>r[1].GetString()=="end").ToArray();
            var paid=trace.Where(r=>r[1].GetString()=="paid").ToDictionary(r=>r[0].GetInt32(),r=>r[28]);
            if (length!=edge+285 || inputs.GetArrayLength()!=length || tape.GetProperty("restore").GetBoolean() ||
                ends.Length!=2*length || trace.Any(r=>r[1].GetString()=="loaded"))
                throw new InvalidDataException($"{name} incomplete ordinary recording");

            var profile=new RootThrowContract("Aster","Birch");
            var continuous=program.Open(true,profile);
            var replay=program.Open(true,profile);
            var checks=new LinkedComparison(program,trace);
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var acquired=new List<int>();
            int stands=0, masks=0;
            for (int t=0;t<length;t++)
            {
                void Check(bool ok,string field)
                {
                    if (!ok) throw new InvalidDataException($"{name}/{t} {field}");
                }
                var keys=inputs[t];
                Check(keys.GetArrayLength()==2 && keys[1-seat].GetInt32()==0 &&
                    keys[seat].GetInt32()==Command(t,edge,seat),"physical tape");
                var pad=new FrameInput(t,(InputBits)keys[0].GetInt32(),(InputBits)keys[1].GetInt32());
                continuous.StepExact(1,_=>pad);
                replay.StepExact(1,_=>pad);
                var step=continuous.LastCommittedStep!;
                var other=replay.LastCommittedStep!;
                Check(step.Input==pad && other.Input==pad && step.FrameBefore==t && other.FrameBefore==t &&
                    step.FrameAfter==t+1 && other.FrameAfter==t+1,"committed input");
                Check(step.Events.SequenceEqual(other.Events),"rollback events");
                var state=step.State;
                var bytes=BattleCheckpoint.Write(state);
                var wire=BattleCheckpoint.Write(other.State);
                replay=program.Open(true,profile,program.Restore(wire));
                Check(bytes.AsSpan().SequenceEqual(wire) &&
                    bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.CurrentState)),"checkpoint bytes");
                digest.AppendData(bytes);
                digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
                checks.Compare(step,ends,replay.CurrentState,digest);

                var e=state.RootThrow!.Execution;
                if (e?.Pending==true) acquired.Add(t);
                Check(e==null || e.Grab.Issuer==seat,"issuer");
                Check(program.Wakeup(state,seat)==default && program.Wakeup(replay.CurrentState,seat)==default,
                    "receiver mask leaked to issuer");
                if (state.SourceTargets is [var link])
                    Check(e!=null && link.AttackerSeat==seat && link.TargetSeat==1-seat && link.AcquiredFrame==e.Grab.Frame &&
                        link.HitId==e.Grab.HitId && state.SourceTargetedBy is [var reverse] && reverse==link,"target identity");
                if (e?.Payment is {} debit && debit.Frame==t)
                {
                    var p=paid[t];
                    Check(p[0].GetInt32()==ends[2*t+seat][3].GetInt32() && p[1].GetInt32()==debit.Request &&
                        p[2].GetInt32()==debit.Damage && debit.Before-debit.Damage==state.Fighter(1-seat).Health,"payment");
                }

                for (int i=0;i<2;i++)
                {
                    var r=ends[2*t+i];
                    int peer=ends[2*t+1-i][3].GetInt32();
                    int body=r[4].GetInt32(), time=r[6].GetInt32();
                    var f=state.Fighter(i);
                    bool victim=i!=seat && e!=null;
                    Check(r[0].GetInt32()==t && r[2].GetInt32()==i && r[28][1].GetInt32()==state.SourceGameTimeBase+t &&
                        r[22].GetInt32()==(e?.Pause ?? 0),"clock/pause");
                    Check(r[10].GetInt32()==f.Health && r[13].GetInt32()==(int)f.Facing,"life/facing");
                    Check(Math.Abs(f.PositionX.ToDouble()-r[11].GetDouble())<=.0001 &&
                        Math.Abs(f.PositionY.ToDouble()-Math.Max(0,-r[12].GetDouble()))<=.0001,"position");
                    Check(r[5].GetInt32()==(victim ? e!.LibrarySeat : i) && r[18].GetBoolean()==(e?.Pending ?? false) &&
                        r[14].GetInt32()==(victim && e!.BoundTo!=null ? peer : -1),"library/pending/binding");
                    int targets=state.SourceTargets?.Count ?? 0;
                    Check(Count(r[16])==(i==seat ? targets : 0) && Count(r[26])==(i!=seat ? targets : 0) &&
                        (targets==0 || targets==1 && (victim ? r[26][0][0] : r[16][0]).GetInt32()==peer),"target links");
                    if (victim)
                    {
                        Check(body==e!.StateNumber && time==e.Time && !r[19].GetBoolean() &&
                            Math.Abs(e.Y-r[12].GetDouble())<=.0001,"receiver body/time/control");
                        if (e.Pending) Check(r[17].GetInt32()==e.Grab.HitId,"HitID");
                    }
                    else if (e!=null && e.Travel==null)
                        Check(body==e.IssuerState && time==e.IssuerTime,"issuer body/time");
                    else
                        Check(f.IsInMove==(body==1500) && (!f.IsInMove || f.MoveElapsedFrames+1==time),"free action");

                    // Only the receiver's 5120 slots and carry into neutral belong to this program.
                    if (i==seat) continue;
                    if (!victim)
                        Check(body==0 && r[19].GetBoolean() && f.LogicState==FighterLogicState.Standing &&
                            f.PositionY==0,"standing/control");
                    if (t>0 && ends[2*t+i-2][4].GetInt32()==5120 && body!=5120)
                    {
                        Check(!victim && time==1,"return to standing");
                        stands++;
                    }
                    var slots=program.Wakeup(state,i);
                    Check(slots==program.Wakeup(replay.CurrentState,i),"slot rollback");
                    if (body==5120 || body==0 && time<=4)
                    {
                        Check((slots.Slot0Ticks,slots.ThrowsOnly,slots.Slot1Ticks)==Slots(r[29]),"NotHitBy slots");
                        masks++;
                    }
                    else Check(slots==default,"stale wake-up slots");
                }
            }
            if (acquired.Count is <1 or >2 || acquired[0]!=94 || acquired.Count==2 && acquired[1]!=edge ||
                stands!=acquired.Count || masks!=31*stands || continuous.CurrentState.RootThrow!.Execution!=null)
                throw new InvalidDataException($"{name} incomplete recovery");
            checks.Finish(acquired.Count);
            if (seat==0 && acquired.Count==2) repeats.Add(edge);
            if (seat==1 && repeats.Contains(edge)!=(acquired.Count==2))
                throw new InvalidDataException($"{name} asymmetric repeat capture");
            ticks+=length;
            hits+=acquired.Count;
            slotTicks+=masks;
            Console.WriteLine($"{name} {length} ticks, hits [{string.Join(",",acquired)}], {masks} slot ticks, " +
                Convert.ToHexString(digest.GetHashAndReset()));
        }
        if (repeats.Count is 0 or 19) throw new InvalidDataException("Missing either misses or repeat captures.");
        Console.WriteLine($"wakeup 38 matches {ticks} ticks, {hits} throws, {hits-38} repeat captures, {slotTicks} slot ticks");
    }

    private static int Count(JsonElement a) => a.ValueKind==JsonValueKind.Null ? 0 : a.GetArrayLength();

    private static int Command(int t,int edge,int seat)
    {
        int back=seat==0 ? 4 : 8;
        if (t is >=4 and <44 || t>=292 && t<edge-43) return 12-back;
        return (t<292 ? t-51 : t-(edge-43)) switch { 0=>2, 1=>2|back, 2=>back, 3=>16, _=>0 };
    }

    private static (int,bool,int) Slots(JsonElement raw)
    {
        int first=0, second=0;
        bool throws=false;
        foreach (var s in raw.EnumerateArray())
        {
            int id=s[0].GetInt32(), time=s[1].GetInt32(), flag=s[2].GetInt32();
            if (time<=0 || !s[3].GetBoolean() || s[4].GetBoolean() || s[5].GetInt32()!=-2 ||
                s[6].GetInt32()!=-1 || s[7].GetInt32()!=-1 || s[8].GetInt32()!=-1)
                throw new InvalidDataException("Unexpected 5120 slot filters.");
            if (id==0 && first==0 && flag is 7 or 9344) (first,throws)=(time,flag==9344);
            else if (id==1 && second==0 && flag==7) second=time;
            else throw new InvalidDataException("Unexpected 5120 slot or mask.");
        }
        return (first,throws,second);
    }
}
