using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class DashComparison
{
    public static void Verify(RealThrowProgram program,string work,string report)
    {
        var matches=new List<object>();
        foreach(int edge in new[]{373,374})
        foreach(bool inside in new[]{true,false})
        foreach(int seat in new[]{0,1})
            matches.Add(Compare(program,work,edge,inside,seat));
        File.WriteAllText(report,JsonSerializer.Serialize(new { image=RealThrowProgram.ImageSha256,matches },
            new JsonSerializerOptions { WriteIndented=true })+"\n");
    }

    private static object Compare(RealThrowProgram program,string work,int edge,bool inside,int a)
    {
        int b=1-a, tap=edge-(inside ? 72 : 71), stop=edge-43, cast=stop+3;
        string name=$"dash-{edge}-{tap-292}-{a}";
        string path=Path.Combine(work,name);
        var tape=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path+".json"));
        var inputs=tape.GetProperty("inputs");
        int frames=tape.GetProperty("frames").GetInt32();
        var trace=File.ReadLines(path+".jsonl").Select(line=>JsonSerializer.Deserialize<JsonElement[]>(line)!).ToArray();
        var end=trace.Where(row=>row[1].GetString()=="end").ToArray();
        var paid=trace.Where(row=>row[1].GetString()=="paid").ToDictionary(row=>row[0].GetInt32(),r=>r[28]);
        var denied=trace.Where(row=>row[1].GetString()=="immune" && row[28][1].GetInt32()==1025)
            .Select(row=>row[0].GetInt32()).ToArray();
        if (end.Length!=2*frames || frames!=edge+285 || inputs.GetArrayLength()!=frames ||
            tape.GetProperty("restore").GetBoolean() || !denied.SequenceEqual(Enumerable.Range(edge,375-edge)))
            throw new InvalidDataException($"{name} sample shape");
        var profile=new RootThrowContract("Aster","Birch") { DashIssuer=a };
        var live=program.Open(true,profile);
        var replay=program.Open(true,profile);
        var checkEdges=new LinkedComparison(program,trace);
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var contacts=new List<int>();
        var debits=new List<int>();
        var own=new List<int>();
        var releases=new List<int>();
        var stands=new List<int>();
        var active=new List<object>();
        var receiverEdges=new List<int[]>();
        var pauseClocks=new List<int[]>();
        int frozen=0, receiverClocks=0;
        for (int t=0;t<frames;t++)
        {
            void Check(bool ok,string message)
            {
                if (!ok) throw new InvalidDataException($"{name}:{t} {message}");
            }
            var pad=new FrameInput(t,(InputBits)inputs[t][0].GetInt32(),(InputBits)inputs[t][1].GetInt32());
            var before=live.CurrentState.RootThrow!.Execution;
            live.StepExact(1,_=>pad);
            replay.StepExact(1,_=>pad);
            var step=live.LastCommittedStep!;
            var other=replay.LastCommittedStep!;
            var s=step.State;
            var bytes=BattleCheckpoint.Write(s);
            var wire=BattleCheckpoint.Write(other.State);
            replay=program.Open(true,profile,program.Restore(wire));
            Check(step.Input==pad && step.FrameBefore==t && step.FrameAfter==t+1 &&
                other.Input==pad && step.Events.SequenceEqual(other.Events),"input or restored event");
            Check(bytes.AsSpan().SequenceEqual(wire) &&
                bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.CurrentState)),"restored checkpoint");
            digest.AppendData(bytes);
            digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
            checkEdges.Compare(step,end,replay.CurrentState,digest);
            var e=s.RootThrow!.Execution;
            var actor=s.Fighter(a);
            var target=s.Fighter(b);
            Check(program.Wakeup(s,a)==default && program.Wakeup(s,b)==program.Wakeup(replay.CurrentState,b),
                "wake-up owner");
            for(int i=0;i<2;i++)
            {
                var native=end[2*t+i];
                var f=s.Fighter(i);
                var peer=end[2*t+1-i][3].GetInt32();
                bool victim=i==b && e!=null;
                Check(native[0].GetInt32()==t && native[2].GetInt32()==i &&
                    native[28][1].GetInt32()==s.SourceGameTimeBase+t && native[22].GetInt32()==(e?.Pause ?? 0),
                    "clock/pause");
                Check(native[5].GetInt32()==(victim ? e!.LibrarySeat : i) &&
                    native[18].GetBoolean()==(e?.Pending ?? false) &&
                    native[14].GetInt32()==(victim && e!.BoundTo!=null ? peer : -1),"library/pending/bind");
                Check(f.Health==native[10].GetInt32() && (int)f.Facing==native[13].GetInt32() &&
                    Math.Abs(f.PositionX.ToDouble()-native[11].GetDouble())<.0001 &&
                    Math.Abs(f.PositionY.ToDouble()-Math.Max(0,-native[12].GetDouble()))<.0001,"position/life");
                bool linked=s.SourceTargets is [var _];
                Check(Count(native[16])==(i==a && linked ? 1 : 0) && Count(native[26])==(i==b && linked ? 1 : 0)
                    && (!linked || (i==a ? native[16][0] : native[26][0][0]).GetInt32()==peer),"target ownership");
                int body=native[4].GetInt32(), time=native[6].GetInt32();
                bool control=native[19].GetBoolean();
                if (victim)
                {
                    Check(body==e!.StateNumber && time==e.Time && !control &&
                        Math.Abs(e.Y-native[12].GetDouble())<.0001,"receiver clock");
                    receiverClocks++;
                }
                else if (i==b)
                {
                    Check(body==0 && control && f.LogicState==FighterLogicState.Standing,"standing");
                    if (t>94) Check(f.LogicStateTicks==time,"neutral clock");
                }
                else if (e!=null && e.Travel==null)
                    Check(body==e.IssuerState && time==e.IssuerTime,"issuer clock");
                else if (f.LogicState.IsRunningState())
                    Check(body==(f.LogicState==FighterLogicState.Running ? 100 : 101) && time==f.LogicStateTicks &&
                        control==(body==101 && f.StunRemainingFrames==1),"run/stop clock");
                else
                    Check(f.IsInMove==(body==1500) && (!f.IsInMove || time==f.MoveElapsedFrames+1),"cast clock");
            }
            if (e?.Pending==true)
            {
                Check(e.Grab.Issuer==a && e.Grab.Frame==t && target.LastThrowStartFrame==(t==94 ? 54 : cast) &&
                    e.Grab.ActiveOffset==(t==94 ? 0 : t-edge) && end[2*t+b][17].GetInt32()==e.Grab.HitId &&
                    e.Payment==null,"acquisition receipt");
                contacts.Add(t);
            }
            if(s.SourceTargets is [var link])
                Check(e!=null && link.AttackerSeat==a && link.TargetSeat==b && link.HitId==e.Grab.HitId &&
                    link.AcquiredFrame==e.Grab.Frame && s.SourceTargetedBy is [var rev] && link==rev,"relation");
            if(e?.Payment is {} payment && payment.Frame==t)
            {
                var row=paid[t];
                Check(row[0].GetInt32()==end[2*t+a][3].GetInt32() && row[1].GetInt32()==payment.Request &&
                    row[2].GetInt32()==payment.Damage && payment.Before-payment.Damage==target.Health,"payment");
                debits.Add(t);
            }
            if(e is { Pause:>0 })
            {
                Check(before!=null && before.Time==e.Time && before.IssuerTime==e.IssuerTime &&
                    before.Payment==e.Payment && before.Y==e.Y && before.X==e.X &&
                    before.NextPause==e.Pause && e.NextPause==e.Pause-1,"pause motion");
                frozen++;
            }
            else if(e!=null)
            {
                if(e.Time<=1 || e.Payment?.Frame==t)
                    receiverEdges.Add([t,e.LibrarySeat,e.StateNumber,e.Time,target.Health]);
                if(e.NextPause>0)
                    pauseClocks.Add([t,e.IssuerTime,e.Time,e.NextPause]);
            }
            if (e is {StateNumber:5100,Time:1}) own.Add(t);
            if(step.Events.Any(x=>x.Type==BattleEventType.ThrowRelease)) releases.Add(t);
            if(before?.StateNumber==5120 && e==null) stands.Add(t);
            if(t>=edge && t<edge+3 && (!inside || t<=375))
            {
                var prior=end[2*(t-1)+a];
                int mask=program.Wakeup(s,b).Slot1Ticks;
                double gap=Math.Abs((actor.PositionX-target.PositionX).ToDouble());
                Check(actor.MoveStartedFrame==cast && prior[8].GetInt32()==19 && prior[9].GetInt32()==t-edge &&
                    mask==Math.Max(0,375-t) && gap==(inside ? 99.640625 : 105.97265625),"active edge");
                active.Add(new { t, elementAge=t-edge, gap, mask, immune=denied.Contains(t), acquired=e?.Pending==true });
            }
        }

        int expected=inside ? 2 : 1;
        if (!contacts.SequenceEqual(inside ? [94,375] : new[]{94}) || debits.Count!=expected ||
            frozen!=12*expected || pauseClocks.Count!=6*expected || own.Count!=expected ||
            releases.Count!=expected || stands.Count!=expected ||
            live.CurrentState.RootThrow!.Execution!=null || live.CurrentState.SourceTargets!=null)
            throw new InvalidDataException($"{name} incomplete finish");
        var operations=checkEdges.Finish(expected);
        Console.WriteLine($"{name} {frames} ticks, hits [{string.Join(",",contacts)}], {frozen} frozen");
        return new {name,issuer=a,tap,stop,cast,frames,active,contacts,debits,own,releases,stands,frozen,receiverClocks,
            receiverEdges,pauseClocks,operations,life=live.CurrentState.Fighter(b).Health,
            digest=Convert.ToHexString(digest.GetHashAndReset())};
    }

    private static int Count(JsonElement a) => a.ValueKind==JsonValueKind.Null ? 0 : a.GetArrayLength();
}
