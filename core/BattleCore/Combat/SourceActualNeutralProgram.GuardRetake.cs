using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasGuardRetake=>_launch?.Low?.GuardRetake==true;

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseGuardRetakeSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system)
    {
        var (a,b)=ParseGuardStartSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system);
        a._launch!.Low!.GuardRetake=true;
        return (a,b);
    }

    // This exception to the conservative last-held check needs a complete
    // first press and release. Never apply it to walks or other postures.
    internal bool FreshGuardPress(SourceActualNeutralHostState prior)
    {
        if(!HasGuardRetake || !HasQuietSource || prior.LastDirection!=0 ||
           prior.PublicRound?.Cast?.Chain?.Sequence?.Launch is not
             {Crouched:true,First:{Damage:0},Route:{Low:false,BackStep:false,GuardSample:{State:120},
              Guard:{Hit:>0},BackGap:null,BackClock:{Held:false} clock} route} ||
           clock.Window!=BackTapWindow || route.Released<=route.GuardStart ||
           prior.LastBackFrame!=route.Released-1)return false;
        var next=clock.Advance(prior.Frame,true,false,out bool doubleBack);
        return !doubleBack && next.Pending==prior.Frame;
    }

    private sealed partial class LaunchPass
    {
        private void SampleGuardTap(bool button)
        {
            if(Route.BackClock is not {} clock)return;
            if(!target.HasGuardRetake || _down || clock.Window!=target.BackTapWindow)
                throw new ArgumentException("Unbound guard tap.");
            var next=clock.Advance(frame,_back,button || Route.Reversal?.Press==frame-1,out bool doubleBack);
            if(doubleBack)
            {
                if(!target.HasGuardWalk || !target.ReturnDecision(Route,frame) || Route.BackGap==null)
                    throw new ArgumentException("Guard double Back is not linked.");
                _doubleBack=true;
            }
            Route=Route with{BackClock=next};
        }

        // Only the still-live shake/slide can admit one new prefix. The
        // receiver's ordinary direction history remains the last held tick.
        private bool FreshGuardTap()=>target.HasGuardRetake && Route.GuardSample is {State:120} &&
            (Route.Guard is {Hit:>0} || target.HasGuardWalk && Route.Guard!=null) && Route.BackClock is {Held:true} clock &&
            clock.Pending==frame && Route.Released>Route.GuardStart;

        // Rebuild independently from the stored input edges, including the
        // part of the episode after the receiver has recovered control.
        private bool CheckGuardTap(int strike,int last)
        {
            bool expected=target.HasGuardRetake && Route.GuardStart==strike &&
                Route.GuardSample is {State:120} && Data.First is {Damage:0};
            if(!expected)
            {
                if(Route.BackClock!=null || Route.Dash!=null)throw new ArgumentException("Unexpected guard clock.");
                return false;
            }
            if(Route.Exit?.Renewed is {} edge &&
               (!target.HasGuardMotion || Route.BackGap is not {} prior || Route.Dash!=null ||
                edge.Lift<=prior.Press || edge.Press<=edge.Lift || edge.Press!=Route.Exit.Walk ||
                edge.Press>last || Route.Released>=0 && Route.Released<=edge.Press))
                throw new ArgumentException("Overlapping Back edges.");
            if(Route.Dash is {} dash && (!target.HasGuardWalk || Route.BackGap==null ||
                Route.Reversal is not {Return:>=0,Press:-1} || dash.Press>last || Route.Guard!=null))
                throw new ArgumentException("Unbound dash history.");
            if(last<strike || last>=SourceLaunch.RouteLimit || !Route.BackAt(strike))
                throw new ArgumentException("Invalid guard sampling interval.");
            var clock=SourceDoubleTapClock.Begin(target.BackTapWindow,strike);
            for(int tick=strike+1;tick<=last;tick++)
            {
                bool button=Route.Reversal?.Press==tick || Route.Reversal?.Press==tick-1;
                clock=clock.Advance(tick,Route.BackAt(tick),button,out bool complete);
                if(complete!=(Route.Dash?.Press==tick))throw new ArgumentException("Unlinked BB in guard history.");
            }
            if(Route.BackClock!=clock)throw new ArgumentException("Guard tap clock drift.");
            return true;
        }
    }
}
