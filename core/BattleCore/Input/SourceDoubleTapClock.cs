namespace NewKOF.BattleCore.Input;

/// <summary>
/// An uninterrupted, unpaused cardinal direction sampled once per input tick.
/// Pending is the first press, or -1 after expiry or completion. A held key
/// remains held across expiry, so it cannot start another command by itself.
/// The source expands repeated directions to a strict release and press.
/// An intervening button edge clears the prefix before the timer resets.
/// The caller owns facing, the source window, and admission of the action.
/// </summary>
public readonly record struct SourceDoubleTapClock(int Window,int Frame,int Pending,bool Held,int Timer=0)
{
    public static SourceDoubleTapClock Begin(int window,int frame)
    {
        if(window is <1 or >120 || frame<0)throw new ArgumentException("Invalid tap window or origin.");
        return new(window,frame,frame,true);
    }

    public SourceDoubleTapClock Advance(int frame,bool down,bool otherEdge,out bool completed)
    {
        if(Window is <1 or >120 || Frame<0 || frame<=Frame || frame-Frame!=1 ||
           Timer<0 || Timer>=Window || Timer>Frame || Pending< -1 || Pending>Frame ||
           Pending>=0 && Frame-Pending!=Timer || Pending==Frame && !Held ||
           Pending<0 && Held && Timer!=0 || otherEdge && down)
            throw new ArgumentException("Invalid or discontinuous tap cursor.");

        // Ikemen matches the second edge before clearing a command whose
        // elapsed time has reached maxtime. A release never resets that time.
        bool pressed=down && !Held;
        completed=pressed && Pending>=0;
        if(pressed && !completed)return Begin(Window,frame);
        if(completed || Pending<0 || Timer+1>=Window)return new(Window,frame,-1,down);
        return new(Window,frame,otherEdge?-1:Pending,down,Timer+1);
    }
}
