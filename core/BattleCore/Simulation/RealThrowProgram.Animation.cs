using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>AIR cursor after a committed tick. Animation and state ownership can differ.</summary>
public readonly record struct ThrowAnimation(int Owner, int Action, int Element, int ElementTime);
public readonly record struct ThrowSignal(int Seat, int Owner, int State, int Ordinal, string Kind,
    IReadOnlyList<int> Parameters);

public sealed partial class RealThrowProgram
{
    // No separate counter to drift on pause or restore. Permanent last elements count
    // forward, finite actions wrap at AnimTime=0 before the next state transition.
    private ThrowAnimation Cursor(int owner,int action,int elapsed)
    {
        int[] ticks=_air[action];
        if (ticks[^1]>0) elapsed%=ticks.Sum();
        for (int i=0;i<ticks.Length;i++)
        {
            if (ticks[i]<0 || elapsed<ticks[i]) return new(owner,action,i+1,elapsed);
            elapsed-=ticks[i];
        }
        throw new InvalidOperationException("Unreachable AIR cursor.");
    }

    private SourceRootThrowExecution? Body(BattleState state)
    {
        if (state.RootThrow?.Ledger?.Contract.Route.Source!=this)
            throw new ArgumentException("Different source program.");
        return state.RootThrow.Execution;
    }

    // Return null outside the converted actions. The pending receiver is still on
    // its previous neutral animation, which is not part of the imported throw.
    public ThrowAnimation? Animation(BattleState state,int seat)
    {
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        var e=Body(state);
        var s=_image.Sequence;
        if (state.RootThrow!.Ledger!.Contract.DashIssuer==seat &&
            RootDash.Cursor(state.Fighter(seat)) is {} motion)
            return motion;
        if (e==null || seat==e.Grab.Issuer && e.IssuerState==Route.Idle)
        {
            var f=state.Fighter(seat);
            return f.IsInMove ? Cursor(seat,s.Entry,f.MoveElapsedFrames+1) : null;
        }
        if (seat==e.Grab.Issuer)
            return e.Pending ? Cursor(seat,s.Entry,Route.Startup+1+e.Grab.ActiveOffset) : Cursor(seat,s.Issuer,e.IssuerTime);
        if (e.Pending) return null;
        var b=Route.RecoveryBody;
        int time=e.Time;
        if (e.StateNumber==Route.Borrowed)
            return time<=s.BorrowedAt ? Cursor(e.Grab.Issuer,s.Borrowed,time) :
                Cursor(e.Grab.Issuer,s.BorrowedNext,time-s.BorrowedAt);
        // 1406 uses ChangeAnim, not ChangeAnim2. The state is still borrowed.
        if (e.StateNumber==Route.Transfer) return Cursor(seat,s.Flight,time);
        if (e.StateNumber==Route.Own) return Cursor(seat,s.Landing,time);
        if (e.StateNumber==b.Bounce) return Cursor(seat,s.Bounce,time);
        if (e.StateNumber==b.Knockdown) return time<=b.DeadTicks ? Cursor(seat,s.Impact,time) :
            Cursor(seat,s.Down,time-b.DeadTicks);
        if (e.StateNumber==b.Rise) return Cursor(seat,s.Rise,time);
        if (e.StateNumber==b.Knockout) return Cursor(seat,s.Knockout,time);
        throw new NotSupportedException("No linked animation.");
    }

    /// <summary>Numeric presentation cues only. No audio, graphics, object spawning or additional hits.</summary>
    public IEnumerable<ThrowSignal> Signals(BattleState committed)
    {
        if (Body(committed) is not { Pending:false, Pause:0 } e) yield break;
        foreach (var cue in _image.Events)
        {
            bool landing=cue.State==Route.Transfer && cue.At==-1;
            if (landing ? e.StateNumber!=Route.Own || e.Time!=1 :
                cue.State!=e.IssuerState || cue.At!=e.IssuerTime-1) continue;
            yield return new(landing ? e.Receiver : e.Grab.Issuer,e.Grab.Issuer,
                cue.State,cue.Ordinal,cue.Kind,Array.AsReadOnly(cue.Args));
        }
    }
}
