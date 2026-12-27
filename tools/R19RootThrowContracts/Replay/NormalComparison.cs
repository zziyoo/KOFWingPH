using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class NormalComparison
{
    internal static void Verify(NormalThrowProgram program,string output,string[] rooms)
    {
        if(rooms.Length==0) throw new ArgumentException("Missing private ordinary traces.");
        var rows=new List<object>();
        var refusals=new List<object>();
        foreach(string room in rooms)
        {
            var label=Path.GetFileName(room).Split('-');
            if(label.Length!=3 || label[2]!="0" ||
               label[0] is not ("near" or "low" or "ko" or "wall" or "inside" or
                   "outside" or "break" or "air" or "clash" or "early" or "pursue"))
                throw new ArgumentException("Unregistered ordinary input.");
            var name=label[0];
            int? boundary=name switch {
                "outside" or "clash"=>51, "air"=>43, "early" or "pursue"=>130, _=>null };
            int a=int.Parse(label[1]),b=1-a;
            var tape=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(room,"input.json")));
            var inputs=tape.GetProperty("inputs");
            var trace=File.ReadLines(Path.Combine(room,"trace.jsonl"))
                .Select(s=>JsonSerializer.Deserialize<JsonElement[]>(s)!).ToArray();
            var end=trace.Where(r=>r[1].GetString()=="end").ToDictionary(r=>(r[0].GetInt32(),r[2].GetInt32()));
            // A later trade of fallback strikes can produce two acquisitions
            // on one tick. The refused prefix never executes that exchange.
            var operations=trace.Where(r=>(boundary==null || r[0].GetInt32()<boundary) &&
                    r[1].GetString() is "acquire" or "bind" or "paid" or "self")
                .ToDictionary(r=>(r[0].GetInt32(),r[1].GetString()!));
            int length=inputs.GetArrayLength();
            if(tape.GetProperty("frames").GetInt32()!=length || end.Count!=2*length ||
                trace.Any(r=>r[1].GetString()=="loaded")) throw new InvalidDataException("Incomplete ordinary trace.");
            var settings=new NormalThrowSettings(a,end[(0,b)][10].GetInt32());
            var run=program.Open(true,settings);
            var replay=program.Open(true,settings);
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int binds=0,markers=0,slots=0;
            int? acquired=null,returned=null,released=null,stood=null;
            RootLifePayment? debit=null;
            int frames=0;
            for (int t=0;t<length && !run.CurrentState.Round.IsFinished;t++)
            {
                void Check(bool valid,string fact)
                {
                    if (!valid) throw new InvalidDataException($"{name}/{a}/{t}: {fact}");
                }
                InputBits Keys(int seat)
                {
                    int keys=inputs[t][seat].GetInt32();
                    Check((keys&~269)==0,"unexpected raw button");
                    return (InputBits)(keys&13)|((keys&256)!=0 ? InputBits.HeavyPunch : 0);
                }
                var pad=new FrameInput(t,Keys(0),Keys(1));
                if (t==boundary)
                {
                    // This is a refused input, never an inferred throw miss or tech.
                    // The independent native audit checks what happened afterwards.
                    var before=BattleCheckpoint.Write(run.CurrentState);
                    foreach(var session in new[]{run,replay})
                    {
                        try
                        {
                            session.StepExact(1,_=>pad);
                            throw new InvalidDataException("Unproved normal input was accepted.");
                        }
                        catch(NotSupportedException)
                        {
                            Check(before.AsSpan().SequenceEqual(BattleCheckpoint.Write(session.CurrentState)),
                                "partial mutation on refusal");
                        }
                    }
                    break;
                }
                run.StepExact(1,_=>pad);
                replay.StepExact(1,_=>pad);
                var step=run.LastCommittedStep!;
                var state=step.State;
                var bytes=BattleCheckpoint.Write(state);
                var restored=program.Restore(BattleCheckpoint.Write(replay.CurrentState));
                Check(bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(restored)) &&
                    step.Events.SequenceEqual(replay.LastCommittedStep!.Events),"rollback");
                replay=program.Open(true,settings,restored);
                digest.AppendData(bytes);
                digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
                var r=state.NormalThrow!;
                for(int i=0;i<2;i++)
                {
                    var n=end[(t,i)];
                    var root=i==a ? r.Actor : r.Target;
                    var f=state.Fighter(i);
                    Check(n[4].GetInt32()==root.State && n[5].GetInt32()==root.Owner && n[6].GetInt32()==root.Time,
                        $"state {i} expected {n[4]}/{n[5]}/{n[6]} got {root.State}/{root.Owner}/{root.Time}");
                    var cursor=program.Animation(state,i);
                    Check(cursor==new NormalCursor(n[7].GetInt32(),n[8].GetInt32(),n[9].GetInt32()),
                        $"AIR {i} expected {n[7]}/{n[8]}/{n[9]} got {cursor}");
                    Check(n[10].GetInt32()==f.Health && n[13].GetInt32()==root.Direction &&
                        root.Direction==(int)f.Facing && n[19].GetBoolean()==root.Control,$"life/direction/control {i}");
                    Check(n[11].GetSingle()==root.X && n[12].GetSingle()==root.Y,
                        $"position {i} expected {n[11]},{n[12]} got {root.X},{root.Y}");
                    Check(Math.Abs(f.PositionX.ToDouble()-root.X)<.001 &&
                        Math.Abs(f.PositionY.ToDouble()-Math.Max(0,-root.Y))<.001,"public coordinates");
                    Check(n[18].GetBoolean()==r.Pending,"pending");
                }
                var issuer=end[(t,a)];
                var target=end[(t,b)];
                if(target.Length>29)
                {
                    int[] actual=new int[2];
                    foreach(var slot in target[29].EnumerateArray())
                    {
                        actual[slot[0].GetInt32()]=slot[1].GetInt32();
                        Check(slot[2].GetInt32()==(slot[0].GetInt32()==0 && r.Mask.ThrowsOnly ? 9344 : 7),"slot attributes");
                    }
                    Check(r.Mask.Slot0Ticks==actual[0] && r.Mask.Slot1Ticks==actual[1],"slots");
                    slots++;
                }
                bool linked=issuer[16].ValueKind==JsonValueKind.Array && issuer[16].GetArrayLength()==1;
                Check(linked==(state.SourceTargets is [var link] && link.AttackerSeat==a && link.TargetSeat==b &&
                    link.HitId==0 && link.AcquiredFrame==r.Contact && state.SourceTargetedBy is [var rev] && rev==link),
                    "target ownership");
                Check(operations.ContainsKey((t,"acquire"))==r.Pending && operations.ContainsKey((t,"bind"))==r.BindOrdinal.HasValue
                    && operations.ContainsKey((t,"paid"))==(r.Payment?.Frame==t),"operation edges");
                if(r.Pending)
                {
                    var got=operations[(t,"acquire")];
                    Check(got[2].GetInt32()==a && got[4].GetInt32()==800 && got[28][1].GetInt32()==129 &&
                        got[28][3].GetInt32()==0 && acquired==null && linked,"S,NT receipt");
                    acquired=t;
                }
                if(r.BindOrdinal.HasValue)
                {
                    Check(target[14].GetInt32()==issuer[3].GetInt32() && target[15].GetInt32()==0,"expired bind");
                    binds++;
                }
                if(r.Payment is {} pay && pay.Frame==t)
                {
                    var n=operations[(t,"paid")][28];
                    Check(debit==null && n[1].GetInt32()==pay.Request && n[2].GetInt32()==pay.Damage &&
                        n[0].GetInt32()==issuer[3].GetInt32() && pay.Before-pay.Damage==state.Fighter(b).Health,"debit");
                    debit=pay;
                }
                if(operations.ContainsKey((t,"self")))
                {
                    Check(r.Target.Owner==b && r.Target.State==5100 && linked,"return");
                    returned=t;
                }
                if(r.Released && released==null) released=t;
                if(r.Released && r.Target.Control && stood==null) stood=t;
                Check(step.Events.Count(e=>e.Type==BattleEventType.ThrowHit && e.Amount==0)==(acquired==t ? 1 : 0)
                    && step.Events.Count(e=>e.Type==BattleEventType.ThrowDamage && e.Amount==debit?.Damage)==(debit?.Frame==t ? 1 : 0)
                    && step.Events.Count(e=>e.Type==BattleEventType.ThrowRelease)==(released==t ? 1 : 0),"events");
                markers+=program.Cues(state).Count();
                frames++;
            }
            if(boundary!=null)
            {
                if(frames!=boundary || length<=frames) throw new InvalidDataException("Missing boundary input.");
                refusals.Add(new {name,issuer=a,pairedPrefix=frames,refusedAt=boundary,
                    digest=Convert.ToHexString(digest.GetHashAndReset())});
                Console.WriteLine($"REFUSED {name}/{a} at {frames}");
                continue;
            }
            if(acquired==null || debit==null || binds!=35 || returned==null || released==null || markers!=7 ||
               run.CurrentState.SourceTargets!=null || (stood==null)!=run.CurrentState.Round.IsFinished)
                throw new InvalidDataException("Incomplete normal throw.");
            bool restarted=run.CurrentState.Round.IsFinished;
            if (restarted)
            {
                var rematch=settings with { Round=settings.Round+1 };
                var fresh=program.Open(true,rematch);
                if(fresh.CurrentState.SourceTargets!=null || fresh.CurrentState.NormalThrow!.Payment!=null ||
                    fresh.CurrentState.Fighter(b).Health!=settings.TargetLife || fresh.CurrentState.Round.IsFinished)
                    throw new InvalidDataException("Stale KO or payment in rematch.");
                // Repeat the actual same input prefix with a new round serial.
                for(int t=0;t<=debit.Frame;t++)
                {
                    int raw=inputs[t][a].GetInt32();
                    var key=(InputBits)(raw&12)|((raw&256)!=0 ? InputBits.HeavyPunch : 0);
                    fresh.StepExact(1,_=>new FrameInput(t,a==0 ? key : 0,a==1 ? key : 0));
                }
                var state=program.Restore(BattleCheckpoint.Write(fresh.CurrentState));
                if(state.SourceTargetRoundSerial!=rematch.Round || state.NormalThrow!.Payment!=debit ||
                    fresh.LastCommittedStep!.Events.Count(e=>e.Type==BattleEventType.ThrowDamage)!=1)
                    throw new InvalidDataException("Round identity or payment did not restart.");
            }
            rows.Add(new {name,issuer=a,receiver=b,frames,slots,acquired,binds,markers,debit,returned,released,stood,restarted,
                ko=run.CurrentState.Round.IsFinished,digest=Convert.ToHexString(digest.GetHashAndReset())});
            Console.WriteLine($"PASS {name}/{a} {frames} ticks");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new {image=NormalThrowProgram.ImageSha256,rows,refusals},
            new JsonSerializerOptions{WriteIndented=true})+"\n");
    }
}
