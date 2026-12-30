namespace NewKOF.BattleCore.Input;

/// <summary>Single horizontal key or X per unpaused scan, for ~F,B,F,x only.
/// Tracks both the overall timer and the age of each surviving step.
/// A completed command is reported once and leaves no prefix.</summary>
public readonly record struct SourceReleaseClock
{
    private int Window {get;init;}
    private int Facing {get;init;}
    private InputBits Held {get;init;}
    private int Start {get;init;}
    private int Release {get;init;}
    private int Back {get;init;}
    private int Turn {get;init;}
    public int Next {get;private init;}

    public static SourceReleaseClock Begin(int window,int facing,int firstFrame)
    {
        if(window<=0 || facing is not (-1 or 1) || firstFrame<0)
            throw new ArgumentException("Invalid horizontal command origin.");
        return new(){Window=window,Facing=facing,Next=firstFrame,Start=-1,Release=-1,Back=-1,Turn=-1};
    }

    public SourceReleaseClock Advance(int frame,InputBits key,out bool completed)
    {
        if(Window<=0 || frame!=Next ||
           key is not (InputBits.None or InputBits.Left or InputBits.Right or InputBits.LightPunch))
            throw new ArgumentException("Unsupported horizontal command sample.");
        var forward=Facing==1?InputBits.Right:InputBits.Left;
        var back=Facing==1?InputBits.Left:InputBits.Right;
        int window=Window;
        int Live(int t)=>t>=0 && frame-t<=window?t:-1;
        int release=Live(Release),away=Live(Back),turn=Live(Turn),start=Start;

        // Command.Step visits [F,x] before [~F,B]. A release and the new
        // direction may match together. Holding B cannot refresh its edge.
        if(away>=0 && key==forward && Held!=forward){turn=frame;away=-1;}
        completed=turn>=0 && key==InputBits.LightPunch && Held!=InputBits.LightPunch;
        if(Held==forward && key!=forward)start=release=frame;
        if(release>=0 && key==back && Held!=back){away=frame;release=-1;}

        // Expiry is tested after matching. A simultaneous ~F does not survive
        // completion, even if the -1 controller cannot afford the special.
        if(completed || start<0 || frame-start>=window || release<0 && away<0 && turn<0)
            start=release=away=turn=-1;
        return this with{Next=checked(frame+1),Held=key,Start=start,Release=release,Back=away,Turn=turn};
    }
}
