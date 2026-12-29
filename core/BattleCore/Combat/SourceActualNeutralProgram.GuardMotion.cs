using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// A controlled body runs on entry. On the following slots the input and
// -1 checks precede the next body, including its AnimTime == 0 transfer.
internal readonly record struct SourceControlWindow(int Entry,int Duration)
{
    public bool Includes(int tick)=>Entry>=0 && tick>Entry && tick-Entry<=Duration;

    public bool At(int tick,int elapsed)=>Includes(tick) && tick-Entry==elapsed;

    public int FirstHeld(int through,Func<int,bool> held)
    {
        for(int age=1;age<=Duration && age<=through-Entry;age++)
            if(held(Entry+age))return Entry+age;
        return -1;
    }
}

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasGuardMotion=>_launch?.Retreat?.FullControl==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseGuardMotionSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat)
    {
        var owners=ParseGuardWalkSession(pair,subject,peer,cast,recovery,session,commands,recast,
            close,release,launch,routes,exit,low,system,retreat);
        owners.Subject._launch!.Retreat!.FullControl=true;
        return owners;
    }

    // Only extend the proven first-impact, standing return with a running
    // physical command clock. Other origins keep their previous horizon.
    private SourceControlWindow ControlWindow(SourceLaunchRoute r,int entry)=>
        new(entry,HasGuardMotion && r.BackClock!=null ? _standingGuard!.Pose.Duration(140) : 1);

    private bool StandingSlot(SourceLaunchRoute r,int tick)=>
        r.Reversal is {Return:>=0} w && r.Pose is {State:140,Control:true,Posture:"S"} p &&
        ControlWindow(r,w.Return).At(tick,p.Time);

    // On a late reply the other root may already be several actions into
    // its idle animation. Anchor the receiver at its actual 12 -> 0 handoff.
    private int PeerIdleStart(SourceLaunch attack)=>
        attack.Press+_launch!.Air[400].Durations.Sum()+(attack.First?.Freeze??0)+1+_launch.Low!.Durations[12];

    private int ReplyAirTime(SourceLaunch attack,int frame)=>
        HasGuardMotion && attack.Route?.BackClock!=null ? frame-PeerIdleStart(attack)+1 : 1;

    private sealed partial class LaunchPass
    {
        // During an uninterrupted return a live Back would already have
        // selected a walk. Never spend the same time on both motion and idle.
        private int FirstWalk(int leave,int last)=>
            target.ControlWindow(Route,leave).FirstHeld(last,Route.BackAt);

        // A second release after the first re-press can also expire. Only
        // accept a fresh direction after matching the strict input history.
        private bool StartWalk(ref SourceActualNeutralFrame d,int leave)
        {
            if(!target.StandingSlot(Route,frame) || d.Time!=frame-leave)
                throw new ArgumentException("Unlinked walk after recovery.");
            var exit=new SourceGuardExit(leave,Walk:frame);
            if(Route.Released>=0)
            {
                var gap=new SourceGuardGap(Route.Released,frame);
                if(Route.BackGap==null)Route=Route with{BackGap=gap};
                else
                {
                    if(!target.HasGuardMotion || Route.BackClock?.Pending!=frame)
                        throw new ArgumentException("Expected a fresh Back after expiry.");
                    exit=exit with{Renewed=gap};
                }
            }
            Route=Route with{Exit=exit,Pose=null,Released=-1};
            Transfer(ref d,20);
            return true;
        }
    }
}
