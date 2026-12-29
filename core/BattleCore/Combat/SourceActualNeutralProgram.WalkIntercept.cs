using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseWalkInterceptSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] recast,byte[] close,byte[] release,byte[] launch,
            byte[] routes,byte[] exit,byte[] low,byte[] system,byte[] retreat,byte[] air,byte[] choices,
            byte[] reply,byte[] intercept)
    {
        var (flyer,runner)=ParseRunWhiffSession(pair,subject,peer,cast,recovery,session,commands,
            recast,close,release,launch,routes,exit,low,system,retreat,air,choices,reply,intercept);
        runner._launch!.Intercept!.ExtendedScan=true;
        return (flyer,runner);
    }

    // This is a restore proof, never an input to movement. ActionPrepare
    // and ActRoot execute the owned 20 / 0 bodies in the normal root slot.
    private void CheckExpiredWalk(SourceReplyRun run,uint origin,SourceActualNeutralFrame peer,int until,bool retired)
    {
        int end=run.Returned;
        int steps=(end<0?until:end)-run.Second;
        if(!HasWalkIntercept || run.Body!=null || run.Impact!=null || run.Push!=null || run.Back>=0 ||
           steps<1 || steps>ApproachLimit || run.Second-run.First<=ForwardTapWindow ||
           (end<0?run.Release!=null || retired:run.Release!=new SourceRunRelease(end) || end>=until))
            throw new ArgumentException("Invalid expired FF evidence.");
        if(retired)return;
        var step=_walk.StandMotion(_walk.ForwardBits);
        uint dx=peer.Facing==1?step.LocalDisplacementX:SourceFloat32.Negate(step.LocalDisplacementX);
        for(int i=0;i<steps;i++)origin=SourceFloat32.Add(origin,dx);
        int state=end<0?20:0;
        int age=end<0?steps:until-end;
        if(peer.State!=state || peer.Animation!=state || peer.PreviousState!=(end<0?0:20) ||
           peer.Time!=age || peer.AirTime!=age || peer.PositionX!=origin || peer.ContactFreeze!=0 ||
           peer.VelocityX!=(end<0?step.VelocityAfterX:0) || peer.Attack!=null)
            throw new ArgumentException("Unproved expired FF position or AIR.");
    }
}
