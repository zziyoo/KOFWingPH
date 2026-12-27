using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// Trace rows are used only after an input tick has committed. The simulation
// receives neither active windows nor per-frame facts from the reference.
internal sealed class LinkedComparison(RealThrowProgram program, JsonElement[][] reference)
{
    private readonly ILookup<int,JsonElement[]> _edges=reference.Where(r=>r[1].GetString()!="end")
        .ToLookup(r=>r[0].GetInt32());
    private int _animations, _bindings, _payments, _transfers, _returns, _pauses, _cues;
    private readonly List<int> _releaseFrames=[];
    private SourceRootThrowExecution? _previous;

    public void Compare(BattleStepResult step,JsonElement[][] ends,BattleState? replay,IncrementalHash digest)
    {
        int t=step.FrameBefore;
        var state=step.State;
        var e=state.RootThrow!.Execution;
        var edges=_edges[t];
        void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidDataException($"Source tick {t}: {message}");
        }
        void Edge(string tag,bool expected,int seat)
        {
            var rows=edges.Where(r=>r[1].GetString()==tag).ToArray();
            Check(expected ? rows.Length==1 && rows[0][2].GetInt32()==seat : rows.Length==0,tag);
        }

        for (int i=0;i<2;i++)
        {
            var cursor=program.Animation(state,i);
            if (replay!=null) Check(cursor==program.Animation(replay,i),"AIR rollback");
            if (cursor is not {} c) continue;
            var r=ends[t*2+i];
            var native=(r[7].GetInt32(),r[8].GetInt32(),r[9].GetInt32());
            Check((c.Action,c.Element,c.ElementTime)==native,$"seat {i} AIR {c} vs {native}");
            Check(c.Owner==(r[4].GetInt32()==1502 ? r[5].GetInt32() : i),"animation owner");
            digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(c));
            _animations++;
        }

        var signals=JsonSerializer.SerializeToUtf8Bytes(program.Signals(state));
        if (replay!=null) Check(signals.AsSpan().SequenceEqual(
            JsonSerializer.SerializeToUtf8Bytes(program.Signals(replay))),"presentation rollback");
        digest.AppendData(signals);
        _cues+=program.Signals(state).Count();
        int a=e?.Grab.Issuer ?? -1;
        bool hit=e?.Pending==true, bound=e?.BoundTo!=null, paid=e?.Payment?.Frame==t;
        bool send=e is { StateNumber:1406, Time:1, Pause:0 };
        bool self=e is { StateNumber:5100, Time:1 };
        bool pause=e is { NextPause:>0, Pause:0 };
        Edge("acquire",hit,a);
        Edge("p2",hit,1-a);
        Edge("bind",bound,a);
        Edge("bound",bound,1-a);
        Edge("life",paid,a);
        Edge("paid",paid,1-a);
        Edge("send",send,a);
        Edge("self",self,1-a);
        Edge("pause",pause,1-a);
        if (hit)
        {
            var p2=edges.Single(x=>x[1].GetString()=="p2");
            Check(p2[28][1].GetInt32()==1025 && e!.Grab.HitId==1500,"S,ST / HitID");
        }
        bool released=_previous!=null && state.SourceTargets?.Count==0 &&
            _previous.StateNumber is not (5120 or 5150);
        void Event(BattleEventType kind,bool expected,int amount)
        {
            var events=step.Events.Where(x=>x.Type==kind).ToArray();
            Check(events.Length==(expected ? 1 : 0) && (!expected ||
                events[0].SourceFighterId==a && events[0].TargetFighterId==1-a &&
                events[0].Frame==t && events[0].Amount==amount),kind.ToString());
        }
        Event(BattleEventType.ThrowHit,hit,0);
        Event(BattleEventType.ThrowDamage,paid,e?.Payment?.Damage ?? 0);
        Event(BattleEventType.ThrowRelease,released,0);
        Event(BattleEventType.Knockout,state.Round.IsFinished,0);
        Check(step.Events.Count(x=>x.Type==BattleEventType.RoundEnded)==(state.Round.IsFinished ? 1 : 0),"round end");
        if (released) _releaseFrames.Add(t);
        if (bound) _bindings++;
        if (paid) _payments++;
        if (send) _transfers++;
        if (self) _returns++;
        if (pause) _pauses++;
        _previous=e;
    }

    public object Finish(int hits)
    {
        if (new[]{_bindings,_payments,_transfers,_returns,_releaseFrames.Count}.Any(n=>n!=hits) || _cues!=8*hits)
            throw new InvalidDataException("Missing or duplicated source edge.");
        return new { animations=_animations, binds=_bindings, payments=_payments, transfers=_transfers,
            returns=_returns, pauseRequests=_pauses, numericCues=_cues };
    }
}
