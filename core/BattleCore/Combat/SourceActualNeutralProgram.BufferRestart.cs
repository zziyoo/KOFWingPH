using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasBufferRestart {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseBufferRestartSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept,byte[] reaction)
    {
        var (a,b)=ParseAfterWhiffSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept,reaction);
        if(a._cast is not {} body || a._release is not [var cmd] || cmd.Keys!="~F,B,F,x" ||
           cmd.Name!=body.Command || cmd.Window!=body.Window || body.Tap!=a.ForwardTapWindow)
            throw new ArgumentException("Inconsistent command sources.");
        a.HasBufferRestart=b.HasBufferRestart=a._closeVariant!.HasBufferRestart=b._closeVariant!.HasBufferRestart=true;
        return (a,b);
    }

    internal bool HasReentry {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseReentrySession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept,byte[] reaction,int initialPower)
    {
        // With full remaining stock the previous command starts a second
        // cast. That is a different chronology, with no missed normal.
        if(initialPower is not (1000 or 1999))throw new ArgumentException("Unsupported pre-miss stock.");
        var (a,b)=ParseBufferRestartSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept,reaction);
        foreach(var program in new[]{a,b,a._closeVariant!,b._closeVariant!})
        {
            program.HasReentry=true;
            program.CastPower=initialPower;
        }
        return (a,b);
    }

    // Only the empty ordinary-contact history may restart here. ValidateRetry
    // already ties the first attempt to its physical walk and original power.
    private bool ConsumedPrefix(SourceRecast? chain,int back,int start,out SourceReleaseClock clock)
    {
        clock=default;
        if(!HasBufferRestart || !HasQuietSource || _cast is not {} body ||
           chain is not {Earlier:null,Attempt:{} retry,Sequence:
               {CanBufferRestart:true,Wall:null,Launch:null,Push:null,Last:{} last} sequence} ||
           retry.Press!=chain.Ready || retry.Turn+1!=retry.Press || retry.Turn-1!=back ||
           chain.Forward<0 || chain.Forward>=back || retry.Press-chain.Forward>body.Window ||
           start<=retry.Press || start-retry.Press>AfterPunchWindow)return false;
        var first=sequence.WhiffWalk is {Press:>=0}?last.Earlier:last;
        if(first is not {Earlier:null} || first.State!=_standard!.AttackState || first.Frame!=retry.Press)
            return false;

        // This slice has fixed facing. Rebuild the small command cursor in
        // relative coordinates from the authenticated F, held B, F and X.
        clock=SourceReleaseClock.Begin(body.Window,1,chain.Forward);
        for(int t=chain.Forward;t<=retry.Press;t++)
        {
            var key=t==retry.Press?InputBits.LightPunch:
                t==chain.Forward || t==retry.Turn?InputBits.Right:InputBits.Left;
            clock=clock.Advance(t,key,out bool complete);
            if(complete!=(t==retry.Press))return false;
        }
        return true;
    }

    internal bool ClearedForwardTap(SourceActualNeutralHostState actor)
    {
        var chain=actor.PublicRound?.Cast?.Chain;
        if(HasReentry && chain?.Sequence?.WhiffWalk is {Reverse:int back,Press:-1} walk)
        {
            if(back!=walk.Start+1 || actor.Frame!=back+1 || actor.LastForwardFrame!=walk.Start ||
               actor.LastBackFrame!=back || actor.LastDirection!=-1 || chain.Attempt==null ||
               !ConsumedPrefix(chain,chain.Attempt.Turn-1,walk.Start,out _))return false;
            var pending=SourceDoubleTapClock.Begin(ForwardTapWindow,walk.Start);
            pending=pending.Advance(back,false,true,out _);
            pending.Advance(actor.Frame,true,false,out bool tapped);
            return !tapped;
        }
        if(!ConsumedPrefix(chain,actor.LastBackFrame,actor.Frame,out _) ||
           actor.LastForwardFrame!=chain!.Attempt!.Turn || actor.LastDirection!=0)return false;
        var tap=SourceDoubleTapClock.Begin(ForwardTapWindow,actor.LastForwardFrame);
        for(int t=actor.LastForwardFrame+1;t<=actor.Frame;t++)
        {
            tap=tap.Advance(t,t==actor.Frame,t==chain.Ready,out bool complete);
            if(complete)return false;
        }
        return true;
    }

    private bool FreshRelease(SourceRecast? chain,SourceWalkRelease edge,int frame,out bool matched)
    {
        matched=false;
        if(chain?.Sequence?.WhiffWalk is not {} walk || walk.Press!=-1 && walk.Press!=frame ||
           edge.Forward!=frame-1 || edge.Time!=frame-walk.Start || edge.Time is <1 or >MaxWhiffSteps ||
           chain.Attempt==null || !ConsumedPrefix(chain,chain.Attempt.Turn-1,walk.Start,out var clock) ||
           edge.Back!=(walk.Reverse??chain.Attempt.Turn-1) ||
           walk.Reverse is int back && (!HasReentry || back!=walk.Start+1 || frame!=back+2))return false;
        for(int t=clock.Next;t<=frame;t++)
        {
            var key=t==frame?InputBits.LightPunch:t==walk.Reverse?InputBits.Left:
                t>=walk.Start?InputBits.Right:InputBits.None;
            clock=clock.Advance(t,key,out matched);
            if(matched!=(t==frame && walk.Reverse!=null))return false;
        }
        return true;
    }
}
