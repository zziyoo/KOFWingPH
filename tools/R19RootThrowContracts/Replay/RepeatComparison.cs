using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class RepeatComparison
{
    internal static void Verify(NormalThrowProgram program,string directory,string output)
    {
        var rows=new List<object>();
        foreach(string name in new[]{"triple","late","exact","spare","low","lowko","early","earlyhold",
                                       "pursue","hold","repress","rematch"})
            for(int seat=0;seat<2;seat++)
                rows.Add(VerifyRoom(program,Path.Combine(directory,$"{name}-{seat}-0"),name,seat));
        File.WriteAllText(output,JsonSerializer.Serialize(new {image=NormalThrowProgram.ImageSha256,rows},
            new JsonSerializerOptions{WriteIndented=true})+"\n");
    }

    private static object VerifyRoom(NormalThrowProgram program,string room,string name,int issuer)
    {
        int receiver=1-issuer;
        var tape=JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(room,"input.json")));
        var inputs=tape.GetProperty("inputs");
        var records=File.ReadLines(Path.Combine(room,"trace.jsonl"))
            .Select(s=>JsonSerializer.Deserialize<JsonElement[]>(s)!).ToArray();
        var ends=records.Where(x=>x[1].GetString()=="end").ToDictionary(x=>(x[0].GetInt32(),x[2].GetInt32()));
        var cameraPath=Path.Combine(room,"..","..","view",Path.GetFileName(room),"trace.jsonl");
        var tracking=name is "triple" or "late"
            ? File.ReadLines(cameraPath).Select(s=>JsonSerializer.Deserialize<JsonElement[]>(s)!)
                .Where(x=>x[1].GetString()=="view" && x[2].GetInt32()==issuer)
                .ToDictionary(x=>x[0].GetInt32(),x=>x[28])
            : null;
        var operations=records.Where(x=>x[1].GetString() is "bind" or "acquire" or "self" or "paid" or "immune")
            .ToDictionary(x=>(x[0].GetInt32(),x[1].GetString()!));
        var settings=new NormalThrowSettings(issuer,ends[(0,receiver)][10].GetInt32()){Pursue=true};
        var live=program.Open(true,settings);
        var copy=program.Open(true,settings);
        var settlements=new List<object>();
        var edges=new List<object>();
        using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int frames=0,binds=0,returns=0,releases=0,hits=0,refused=0,rounds=1,knockouts=0;
        int i=0;
        void Check(bool ok,string message)
        {
            if(!ok) throw new InvalidDataException($"{name}/{issuer}/{i} {message}");
        }
        Check(!tape.GetProperty("restore").GetBoolean() && ends.Count==2*inputs.GetArrayLength() &&
              tape.GetProperty("frames").GetInt32()==inputs.GetArrayLength(),"truncated input");
        for(;i<inputs.GetArrayLength();i++)
        {
            if(live.CurrentState.Round.IsFinished)
            {
                if(name!="rematch") break;
                // Do not advance the simulator through an unimplemented win pose.
                // The reference returns to playable state after the round intro.
                if(ends[(i,issuer)][23].GetInt32()!=2 || !ends[(i,issuer)][19].GetBoolean() ||
                    !ends[(i,receiver)][19].GetBoolean()) continue;
                live=program.NextPlayableRound(live.CurrentState);
                copy=program.NextPlayableRound(copy.CurrentState);
                settings=live.CurrentState.NormalThrow!.Settings;
                Check(++rounds==settings.Round && i==709 && live.CurrentState.SourceTargets==null &&
                    live.CurrentState.NormalThrow.Payment==null && live.CurrentState.NormalThrow.Pursuit!.History==null,
                    "stale rematch");
            }
            var before=live.CurrentState;
            int tick=before.Frame;
            InputBits Pad(int seat)
            {
                int k=inputs[i][seat].GetInt32();
                Check((k&~268)==0,"unknown input");
                return (InputBits)(k&12)|((k&256)==0 ? 0 : InputBits.HeavyPunch);
            }
            var input=new FrameInput(tick,Pad(0),Pad(1));
            if(before.NormalThrow!.Actor.State==800)
            {
                foreach(var session in new[]{live,copy})
                {
                    var stable=session.CurrentState;
                    try
                    {
                        session.StepExact(1,_=>input);
                        throw new InvalidDataException("Unexpected NT fallback.");
                    }
                    catch(NotSupportedException) {Check(stable==session.CurrentState,"partial fallback");}
                }
                refused=i;
                break;
            }
            live.StepExact(1,_=>input);
            copy.StepExact(1,_=>input);
            var step=live.LastCommittedStep!;
            var state=step.State;
            var bytes=BattleCheckpoint.Write(state);
            var recovered=program.Restore(BattleCheckpoint.Write(copy.CurrentState));
            Check(bytes.AsSpan().SequenceEqual(BattleCheckpoint.Write(recovered)) &&
                step.Events.SequenceEqual(copy.LastCommittedStep!.Events),"readback or events");
            copy=program.Open(true,settings,recovered);
            digest.AppendData(bytes);
            digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(step.Events));
            var r=state.NormalThrow!;
            if(tracking!=null)
            {
                var v=tracking[i];
                Check(r.Pursuit!.Camera.Center==v[0].GetSingle() && r.Pursuit.Camera.Scale==v[1].GetSingle(),
                    $"camera {r.Pursuit.Camera} expected {v[0]} {v[1]}");
            }
            for(int j=0;j<2;j++)
            {
                var n=ends[(i,j)];
                var root=j==issuer ? r.Actor : r.Target;
                var cursor=program.Animation(state,j);
                var expected=new NormalCursor(n[7].GetInt32(),n[8].GetInt32(),n[9].GetInt32());
                Check(root.State==n[4].GetInt32() && root.Owner==n[5].GetInt32() && root.Time==n[6].GetInt32() &&
                    root.Control==n[19].GetBoolean() && r.Pending==n[18].GetBoolean(),$"root {j} {root}");
                Check(cursor==expected,$"clock {j} {cursor} expected {expected}");
                Check(root.X==n[11].GetSingle() && root.Y==n[12].GetSingle(),
                    $"xy {j} {root.X}/{root.Y} expected {n[11]}/{n[12]} view {r.Pursuit!.Camera}");
                Check(root.Direction==n[13].GetInt32() && state.Fighter(j).Health==n[10].GetInt32(),"life or direction");
                Check(!n[20].GetBoolean() && n[21].GetInt32()==0 && n[22].GetInt32()==0,"unproved freeze");
                int[] slots=[0,0];
                foreach(var slot in n[29].EnumerateArray())
                {
                    int index=slot[0].GetInt32();
                    slots[index]=slot[1].GetInt32();
                    Check(slot[2].GetInt32()==(index==0 && (j==issuer || r.Mask.ThrowsOnly) ? 9344 : 7),"slot mask");
                }
                Check(j==issuer ? r.Pursuit!.IssuerProtection==slots[0] && slots[1]==0 :
                    r.Mask.Slot0Ticks==slots[0] && r.Mask.Slot1Ticks==slots[1],$"slot {j} {slots[0]}/{slots[1]}");
            }
            var actor=ends[(i,issuer)];
            var victim=ends[(i,receiver)];
            bool linked=actor[16].ValueKind==JsonValueKind.Array && actor[16].GetArrayLength()==1;
            Check(linked ? state.SourceTargets is [var link] && link.AcquiredFrame==r.Contact &&
                link.AttackerSeat==issuer && link.TargetSeat==receiver && link.HitId==0 &&
                state.SourceTargetRoundSerial==rounds && state.SourceTargetedBy is [var rev] && rev==link :
                state.SourceTargets==null && state.SourceTargetedBy==null,"grant or release");
            bool hit=operations.TryGetValue((i,"acquire"),out var grant);
            bool payment=operations.TryGetValue((i,"paid"),out var paid);
            bool returned=operations.TryGetValue((i,"self"),out var self);
            bool release=before.SourceTargets!=null && !linked;
            if(r.Actor.State==800)
            {
                var blocked=state.Fighter(issuer);
                Check(blocked.LogicState==FighterLogicState.Active && blocked.MoveStartedFrame==tick &&
                    blocked.MoveElapsedFrames==1 && blocked.StunRemainingFrames==0 &&
                    blocked.HitConfirmFrame==-1 && !linked &&
                    state.Fighter(receiver).LogicState==FighterLogicState.Standing,"denied public state");
            }
            Check(hit==r.Pending && hit==(r.Contact==tick) && payment==(r.Payment?.Frame==tick) &&
                operations.ContainsKey((i,"bind"))==r.BindOrdinal.HasValue &&
                operations.ContainsKey((i,"immune"))==(r.Actor.State==800),"edge");
            if(hit)
            {
                Check(grant![4].GetInt32()==800 && grant[28][1].GetInt32()==129 && grant[28][3].GetInt32()==0 &&
                    victim[17].GetInt32()==0 && before.SourceTargets==null && linked && r.Payment==null,"NT identity");
                hits++;
            }
            if(r.BindOrdinal!=null)
            {
                Check(victim[14].GetInt32()==actor[3].GetInt32() && victim[15].GetInt32()==0,"bind");
                binds++;
            }
            if(returned || payment)
            {
                var op=(returned ? self : paid)!;
                Check(op[2].GetInt32()==receiver && op[5].GetInt32()==issuer &&
                    op[4].GetInt32()==before.NormalThrow.Target.State &&
                    op[6].GetInt32()==before.NormalThrow.Target.Time &&
                    program.Animation(before,receiver)==new NormalCursor(op[7].GetInt32(),op[8].GetInt32(),op[9].GetInt32()),
                    "pre-controller receiver clock");
                if(returned)
                {
                    Check(r.Target.State==5100 && r.Target.Owner==receiver && linked,"self");
                    returns++;
                }
                else
                {
                    var debit=r.Payment!;
                    Check(debit.Request==op[28][1].GetInt32() && debit.Damage==op[28][2].GetInt32() &&
                        debit.Before==before.Fighter(receiver).Health && debit.Before-debit.Damage==state.Fighter(receiver).Health,
                        "debit");
                    settlements.Add(new {round=rounds,contact=r.Contact,hitId=0,debit,restored=recovered.NormalThrow!.Payment});
                }
            }
            Check(step.Events.Count(e=>e.Type==BattleEventType.ThrowHit && e.Amount==0)==(hit ? 1 : 0) &&
                step.Events.Count(e=>e.Type==BattleEventType.ThrowDamage && e.Amount==r.Payment?.Damage)==(payment ? 1 : 0) &&
                step.Events.Count(e=>e.Type==BattleEventType.ThrowRelease)==(release ? 1 : 0),"settled events");
            if(release) releases++;
            if(state.Round.IsFinished) knockouts++;
            if(hit || payment || returned || release || r.Actor.State==800 || (r.Released && r.Target.Time==1 && r.Target.Control))
                edges.Add(new {i,round=rounds,tick,hit,payment,returned,release,blocked=r.Actor.State==800,
                    owner=r.Target.Owner,body=r.Target.State,time=r.Target.Time,air=program.Animation(state,receiver)});
            frames++;
        }
        int expectedHits=name switch {"early" or "earlyhold"=>1,"triple" or "lowko"=>3,"rematch"=>4,_=>2};
        Check(hits==expectedHits && settlements.Count==hits && returns==hits && releases==hits && binds==35*hits &&
            refused==(expectedHits==1 ? 216 : 0) && rounds==(name=="rematch" ? 2 : 1) &&
            knockouts==(name is "exact" or "lowko" or "rematch" ? 1 : 0),"incomplete path");
        Console.WriteLine($"PASS {name}/{issuer} {frames} frames {hits} contacts");
        return new {name,issuer,receiver,rounds,frames,binds,hits,refused,knockouts,settlements,edges,
            digest=Convert.ToHexString(digest.GetHashAndReset())};
    }
}
