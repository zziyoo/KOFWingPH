using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.State;

// A held interval, not a per-tick position or button recording.
public sealed record SourceBackRun(int Press,int Release,SourceBackRun? Earlier);
public sealed record SourceNeutralMotion(SourceDoubleTapClock Clock,int LastBack,
    SourceBackRun? Runs=null,SourceGuardDash? Dash=null,SourceGuardDash? First=null,
    SourceGuardDash? Second=null,int End=-1)
{
    internal static bool Eligible(SourceLaunch? q)=>q is
        {Crouched:true,First:{Damage:0,Paid:true},Route:{End:>=0,Low:false,GuardSample:{State:120},
         BackClock:{Held:false},Dash:null,Reversal:{Press:-1,Return:>=0}}};

    internal static SourceNeutralMotion Start(SourceLaunchRoute r)=>new(r.BackClock!.Value,r.Released-1);

    internal SourceNeutralMotion Sample(int frame,bool held,out bool bb)
    {
        var next=Clock.Advance(frame,held,false,out bb);
        var run=Runs;
        if(held && !Clock.Held)
        {
            if(Dash!=null || Second!=null || run?.Earlier?.Earlier?.Earlier!=null)
                throw new ArgumentException("Unexpected new direction during or after retreat.");
            run=new(frame,-1,run);
        }
        if(!held && Clock.Held)run=run! with{Release=frame};
        if(held && frame-run!.Press>(Dash==null?2:Clock.Window))
            throw new ArgumentException("Unverified extended backward hold.");
        return this with{Clock=next,LastBack=held?frame:LastBack,Runs=run};
    }

    internal SourceNeutralMotion FinishDash()
    {
        if(Dash is not {Land:>=0} || Second!=null || Clock.Held)
            throw new ArgumentException("Incomplete neutral landing.");
        return First==null?this with{First=Dash,Dash=null}:this with{Second=Dash,Dash=null};
    }

    internal void CheckInput(SourceActualNeutralHostState h)
    {
        if(Clock.Frame!=(End<0?h.Frame:End)-1 || End< -1 || End>=h.Frame ||
           LastBack!=h.LastBackFrame || (End<0 ? h.LastDirection!=(Clock.Held?-1:h.Root.Pursuit?.Drive is {Release:-1}?1:0) :
           Clock.Held || h.LastForwardFrame<End || Dash!=null) ||
           (Dash!=null)!=(h.Root.State is 105 or 106 || h.Root.Pursuit?.LivePose!=null))
            throw new ArgumentException("Neutral retreat input drift.");
        if(h.QuietSource && h.Root.Pursuit?.Drive is {} drive &&
           (drive.Walk>=0?drive.Walk!=End || drive.Release!=-1 :
            End<0 && h.LastForwardFrame!=(drive.Release<0?h.Frame:drive.Release)-1))
            throw new ArgumentException("Recovery direction drift.");
        int next=Clock.Frame+1,count=0;
        for(var r=Runs;r!=null;r=r.Earlier)
        {
            if(++count>4 || r.Press<=h.Root.CompletedLaunch!.Route!.End || r.Press>=next ||
               (r.Release==-1?r!=Runs || !Clock.Held:r.Release<=r.Press || r.Release>=next))
                throw new ArgumentException("Overlapping direction intervals.");
            next=r.Press;
        }
    }

    internal bool Held(int tick)
    {
        for(var r=Runs;r!=null;r=r.Earlier)
            if(tick>=r.Press)return r.Release<0 || tick<r.Release;
        return false;
    }
}
