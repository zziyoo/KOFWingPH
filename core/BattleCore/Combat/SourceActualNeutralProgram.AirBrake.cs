using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

// Physical edges only. Back is the last held sample on SourceReplyRun.
// Revalidation derives the state, guard eligibility and contact afresh.
public sealed record SourceRunRelease(int Frame,int BackFrom=-1);

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasAirBrake=>_launch?.Intercept?.Brake!=null;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseAirBrakeSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseAirPushSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        // The lower loader authenticated the complete intercept product.
        using var doc=JsonDocument.Parse(intercept);
        flyer._launch!.Intercept!.Brake=new(doc.RootElement);
        return (flyer,runner);
    }

    private sealed class RunBrake
    {
        private readonly int _animation;
        private readonly uint _velocity;
        internal RunBrake(JsonElement source)
        {
            var state=source.GetProperty("brake");
            var entry=Fields(state);
            var change=source.GetProperty("ops")[6];
            var end=Fields(state.GetProperty("controllers").EnumerateArray().Single());
            _animation=int.Parse(entry["anim"]);
            _velocity=Bits(float.Parse(entry["velset"],System.Globalization.CultureInfo.InvariantCulture));
            if(state.GetProperty("number").GetInt32()!=101 || change.GetProperty("value").GetString()!="101" ||
               change.GetProperty("ctrl").GetString()!="1" || entry["type"]!="S" || entry["physics"]!="S" ||
               state.GetProperty("headerAxes").GetProperty("movetype").GetProperty("value").GetString()!="I" ||
               _animation!=101 || _velocity!=0 || end["type"]!="ChangeState" ||
               end["trigger1"]!="AnimTime = 0" || end["value"]!="0" || end["ctrl"]!="1")
                throw new ArgumentException("Unlinked run brake source.");

            static Dictionary<string,string> Fields(JsonElement item)=>item.GetProperty("entries")
                .EnumerateArray().ToDictionary(row=>row[0].GetString()!,row=>row[1].GetString()!);
        }

        internal SourceReplyRun Sample(SourceReplyRun run,int frame,int release,bool forward,bool back,
            int releaseLead=2,int releaseLag=0)
        {
            if(forward && run.Release==null)return run;
            int remaining=run.Second+release-frame;
            if(forward || remaining < -releaseLag || remaining>releaseLead)
                throw new ArgumentException("Unproved release or renewed run.");
            var edge=run.Release??new SourceRunRelease(frame);
            if(!back)return run with{Release=edge};
            if(edge.BackFrom<0)
            {
                if(edge.Frame!=frame && remaining!=0)
                    throw new ArgumentException("Unproved delayed Back.");
                edge=edge with{BackFrom=frame};
            }
            else if(run.Back!=frame-1)throw new ArgumentException("Second Back during brake.");
            return run with{Release=edge,Back=frame};
        }

        // Run the nested 101 before the engine's standing guard check. Its
        // only controller tests AnimTime = 0, false on the first finite cell.
        internal SourceRunPose Enter(SourceRunPose from,int duration,ActualRunTrace? trace)
        {
            if(duration<=0)throw new ArgumentException("Unsupported brake AIR.");
            if(trace!=null){trace.transfers++;trace.animWrites++;trace.sites++;trace.reads++;}
            return new(101,from.State,1,_animation,1,from.X,_velocity);
        }
    }
}
