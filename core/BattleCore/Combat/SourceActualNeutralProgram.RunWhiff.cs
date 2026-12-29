using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

// The prefix clock continues through the far punch's hit pause. A miss
// retires the run without manufacturing a contact or a payment.
// FF clears its pending step on completion. Keep the last held sample
// as well so the first edge and its duration remain independently verifiable.
public sealed record SourceFarRun(SourceDoubleTapClock FirstHold,SourceDoubleTapClock Clock,int Returned=-1)
{
    // A fresh Forward after expiry belongs to ordinary walking. Preserve
    // its own pending command clock separately from the spent first hold.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Walking {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LateStart {get;init;}
    // One-based sample within the first live reply cell when FF completes.
    // This is recovered from the command and AIR cursors on every restore.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ActiveTick {get;init;}

    // Bounds of the observed input domain, not a CMD trigger. The action
    // must also have a live source cell and an unexpired physical FF.
    internal static int ActiveLimit(bool lateBrake)=>lateBrake?3:2;
}

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasGroundSeparation=>_launch?.Intercept?.GroundSeparation==true;
    internal bool HasPushRecheck=>_launch?.Intercept?.PushRecheck==true;
    internal bool HasRunBrake=>_launch?.Intercept?.LateBrake==true;
    internal bool HasActiveIntercept=>_launch?.Intercept?.ActiveIntercept==true;
    internal bool HasThirdScan=>_launch?.Intercept?.ThirdScan==true;
    internal bool HasWalkIntercept=>_launch?.Intercept?.ExtendedScan==true;
    internal bool HasRunWhiff=>_launch?.Intercept?.FarEnabled==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRunWhiffSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseAirBrakeSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.FarEnabled=true;
        return (flyer,runner);
    }

    private sealed partial class InterceptLibrary
    {
        internal bool FarEnabled;
        internal bool ExtendedScan;
        internal bool ThirdScan;
        internal bool ActiveIntercept;
        internal bool LateBrake;
        internal bool PushRecheck;
        internal bool GroundSeparation;

        private SourceReplyRun SampleFar(SourceReplyRun? before,SourcePursuit p,int frame,bool forward,bool back)
        {
            if(Brake==null || p.Stop-p.Walk is <0 or >5 || back || p.Drive!=null ||
               p.Hit is not {Paid:true} hit || hit.Interrupted.Press!=p.Press ||
               p.Choice!.State!=_runner.AttackState)
                throw new ArgumentException("Unlinked far run prefix.");
            // AnimTime = 0 returns to idle in the body, *after* -1. The
            // first controllable command scan is the next action. Pause
            // counts the contact sample, so the extra frozen ticks are P-1.
            int ready=p.Press+_runner.Duration(p.Choice.State)+(_runner._pause-1)+1;
            if(before==null)
            {
                if(!forward || frame>=ready || ready-frame>Window+1)
                    throw new ArgumentException("Unverified far direction origin.");
                var initial=SourceDoubleTapClock.Begin(Window,frame);
                return new(frame){Far=new(initial,initial)};
            }
            if(before.Far is not {} prefix)throw new ArgumentException("Missing far direction history.");
            if(before.Second<0)
            {
                var clock=prefix.Clock.Advance(frame,forward,false,out bool complete);
                if(frame<ready)
                {
                    // A completed FF while 200 still owns the scan has no
                    // verified walk continuation. Never defer it to idle.
                    if(complete || forward && frame-before.First>1)
                        throw new ArgumentException("Unavailable far cancel.");
                    return before with{Far=prefix with{Clock=clock,FirstHold=forward?clock:prefix.FirstHold}};
                }
                if(ExtendedScan && hit.Reply?.Press==ready-1)
                {
                    // The existing two scans also permit a fresh walk after expiry.
                    if(frame==ready && !forward)
                        return before with{Far=prefix with{Clock=clock}};
                    if(forward && frame-ready is 0 or 1 && !prefix.Clock.Held &&
                       (complete || clock.Pending==frame && frame-before.First>Window))
                        return before with{Second=frame,Far=prefix with{Clock=clock,Walking=!complete}};
                    if(ThirdScan && hit.Reply is {Active:true} reply && reply.Age==frame-reply.Press)
                    {
                        // Bound the observed scan window by the first live
                        // cell. The command itself still needs both edges.
                        // Neither the eventual overlap nor the run duration
                        // is known when this choice is made.
                        var air=_fighter._launch!.Reply!.Geometry;
                        int firstBox=Array.FindIndex(air.Attack,boxes=>boxes.Length!=0);
                        int startup=air.Durations.Take(firstBox).Sum();
                        int sample=reply.Age+1-startup;
                        int last=ActiveIntercept && firstBox>=0
                            ?Math.Min(SourceFarRun.ActiveLimit(LateBrake),air.Durations[firstBox]):0;
                        if(!forward && clock.Pending==before.First && sample<last)
                            return before with{Far=prefix with{Clock=clock}};
                        if(forward && complete && sample>=0 && sample<=last)
                            return before with{Second=frame,Far=prefix with{Clock=clock,LateStart=true,ActiveTick=sample}};
                    }
                    throw new ArgumentException("Unlinked post-punch edge.");
                }
                if(frame!=ready || !complete || hit.Reply?.Press!=ready-1)
                    throw new ArgumentException("Missing live FF on the first controlled scan.");
                return before with{Second=frame,Far=prefix with{Clock=clock}};
            }
            if(before.Impact!=null || before.Body?.State==101 || prefix.Returned>=0)
            {
                if(forward)throw new ArgumentException("Unproved input during brake recovery.");
                return before;
            }
            if(ExtendedScan && prefix.Walking)
            {
                // No back, renewed Forward or cancel. The common walk body
                // owns all motion, including the stop in the state 0 body.
                var clock=prefix.Clock.Advance(frame,forward,false,out bool complete);
                if(complete || forward && (frame-before.Second>=_runner.ApproachLimit ||
                   hit.Pose.State!=600 || !prefix.Clock.Held))
                    throw new ArgumentException("Unproved walk after FF expiry.");
                return before with{Release=forward?null:new SourceRunRelease(frame),
                    Far=prefix with{Clock=clock,Returned=forward?-1:frame}};
            }
            if(ActiveIntercept && prefix.ActiveTick>0)
            {
                // The release window is measured against the authored minimum
                // run Time. A later FF moves that origin, not the aerial clock.
                // Only a retired attack and uninterrupted approach may spend
                // one extra movement update at the minimum. Move still tests
                // Time and the actual release independently for 100 -> 101.
                bool landed=hit is {Reply.Active:false,Pose:{State:52,Previous:600}};
                int extra=LateBrake && landed && before.Body is {State:100} &&
                    before.Release==null && before.Push==null ? 1 : 0;
                if(forward && frame-before.Second>=Release+extra)
                    throw new ArgumentException("Unlinked active chase extension.");
                return Brake.Sample(before,frame,Release,forward,false,
                    releaseLead:1+prefix.ActiveTick,releaseLag:extra);
            }
            if(forward && frame-before.Second>=Release && !(ExtendedScan && frame-before.Second==Release))
                throw new ArgumentException("Continued far chase not linked.");
            return Brake.Sample(before,frame,Release,forward,false);
        }

        private SourceReplyRun FinishBrake(SourceReplyRun run,SourceRunPose pose,int frame,ActualRunTrace? trace)
        {
            if(!FarEnabled || run.Far==null || pose.Animation!=101 || pose.Time!=pose.AirTime ||
               pose.Previous!=100 || pose.Vx!=0 || run.Impact!=null)
                throw new ArgumentException("Unverified brake cursor.");
            int remaining=_air[pose.Animation].Durations.Sum()-pose.AirTime;
            if(remaining<0)throw new ArgumentException("Expired brake.");
            if(trace!=null){trace.sites++;trace.reads++;}
            if(remaining>0)return run with{Body=pose with{Time=pose.Time+1,AirTime=pose.AirTime+1}};
            // The sole authenticated 101 controller changes to controlled
            // state 0 at AnimTime = 0. SprintPass runs the idle body now.
            if(trace!=null){trace.transfers++;trace.animWrites++;}
            return run with{Body=new(0,pose.State,1,0,1,pose.X,0),Far=run.Far with{Returned=frame}};
        }
    }
}
