using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>One committed stationary, owner-authored posture cursor. The null
/// body after a return is an explicit handoff: the caller must run the neutral
/// owner. This component never substitutes a public common crouch body.</summary>
public sealed record SourceAuthoredPostureCursor(SourceAuthoredPostureFrame? Frame,int Facing,bool ReturnedToNeutral);

/// <summary>Scoped positive-state scheduling for the authenticated authored
/// crouch product. The caller supplies live physical down and both actors'
/// world-X positions at command time. Attack selection, other negative states,
/// collision, pauses, movement, and the neutral destination are outside scope.
/// </summary>
public sealed class SourceAuthoredPostureHost(SourceAuthoredPostureBodyProgram body)
{
    private static void Require(bool ok,string why)
    { if(!ok)throw new ArgumentException(why); }
    private static bool Direction(int facing)=>facing is -1 or 1;
    private int Duration(int anim)=>body.AnimationDurations(anim).Sum();

    public SourceAuthoredPostureCursor Begin(int previousState,bool control,int priority,uint velocityX,int facing,bool down)
    {
        Require(previousState is 0 or 20 && control && down && Direction(facing) && SourceFloat32.Finite(velocityX),
            "Author-owned ground crouch requires controllable standing or walking and physical down.");
        // Native prepare zeroes X on entry from these two standing states.
        return Run(body.Enter(10,control,priority,0),facing);
    }

    // A real authored crouch normal's ChangeState executes 11's positive
    // body on the same tick. No additional command-phase auto-turn is run.
    internal SourceAuthoredPostureCursor ResumeCrouchAttack(SourceGroundNormalResult result,int facing)
    {
        Require(result.ReturnRequested&&result.State==11&&result.Move=="I"&&Direction(facing),"Unproved attack return to posture");
        return Run(body.Enter(11,true,0,0),facing);
    }

    public void Validate(SourceAuthoredPostureCursor cursor)
    {
        Require(Direction(cursor.Facing) && !cursor.ReturnedToNeutral && cursor.Frame is not null,"Posture cursor is outside the local host.");
        var f=cursor.Frame!;
        Require(f.State is 10 or 11 or 12 && f.Control && f.Time>0 && f.Time<int.MaxValue &&
            SourceFloat32.Finite(f.VelocityX) && SourceFloat32.Sign(f.VelocityX)==0 &&
            (f.State==11||f.VelocityX==0),"Unsupported posture motion or control.");
        bool clock=f.State==11
            ? f.Animation==11&&f.AnimTime==0 || f.Animation==6&&f.AnimTime>=1-Duration(6)&&f.AnimTime<=0&&f.Time>f.AnimTime+Duration(6)
            : f.Animation==f.State&&f.Time<=Duration(f.State)&&f.AnimTime==f.Time-Duration(f.State);
        Require(clock,"Unreachable authored posture clock.");
        // Source body also verifies the exact declared type, physics and priority.
        _=body.Evaluate(f);
    }

    public SourceAuthoredPostureCursor Step(SourceAuthoredPostureCursor prior,bool down,uint ownX,uint opponentX)
    {
        Validate(prior);
        Require(SourceFloat32.Finite(ownX)&&SourceFloat32.Finite(opponentX),"Nonfinite posture world geometry.");
        var f=prior.Frame!;
        int facing=prior.Facing;
        // Root auto-turn is a command-phase rule for state 11, before prepare.
        if(f.State==11&&SourceFloat32.RelativeXBehind(ownX,opponentX,facing))
        {
            facing=-facing;
            // Native setFacing multiplies horizontal velocity by -1, including signed zero.
            f=f with{VelocityX=SourceFloat32.Negate(f.VelocityX)};
            if(f.Animation!=6)f=f with{Animation=6,AnimTime=-Duration(6)};
        }
        // Authored state 10 is crouching already. Release during its startup
        // enters 12 without waiting for the 10->11 transfer. Re-hold in 12
        // is standing and enters 10 without finishing the rise animation.
        if(!down&&f.State is 10 or 11)f=body.Enter(12,f.Control,f.SpritePriority,f.VelocityX);
        else if(down&&f.State==12)f=body.Enter(10,f.Control,f.SpritePriority,0);
        return Run(f,facing);
    }

    private SourceAuthoredPostureCursor Run(SourceAuthoredPostureFrame f,int facing)
    {
        var step=body.Evaluate(f);
        if(step.TargetState==11&&f.State==10)
        {
            // Native ChangeState executes the destination's body during the
            // same action phase. Advance the destination AIR exactly once.
            f=body.Enter(11,step.Frame.Control,step.Frame.SpritePriority,step.Frame.VelocityX);
            step=body.Evaluate(f);
        }
        else if(step.TargetState==0&&f.State==12)
            return new(null,facing,true);
        Require(!step.TargetState.HasValue,"Unexpected posture state transfer.");
        f=step.Frame;
        if(step.ChangeAnimation is int anim)
        {
            Require(f.State==11&&f.Animation==6&&anim==11,"Unexpected posture animation transfer.");
            f=f with{Animation=anim,AnimTime=-Duration(anim)};
        }
        // Standing physics applies its positive cutoff after body execution,
        // canonicalizing stationary negative zero; crouch physics preserves it.
        Require(SourceFloat32.Sign(f.VelocityX)==0,"Unproved nonstationary posture physics.");
        uint velocity=f.Physics=="S"?0u:f.VelocityX;
        var next=new SourceAuthoredPostureCursor(f with{Time=checked(f.Time+1),AnimTime=Math.Min(0,f.AnimTime+1),VelocityX=velocity},facing,false);
        Validate(next);
        return next;
    }
}
