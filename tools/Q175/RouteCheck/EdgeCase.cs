using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

// Physical release and press boundaries only. The engine supplies all
// posture, attack, movement and payment decisions.
internal sealed record EdgeCase(int BackUp,int DownUp,SourceGuardGap? Back=null,SourceGuardGap? Down=null)
{
    internal static Dictionary<string,EdgeCase> All {get;}=new()
    {
        ["retreat"]=new(615,598),["long-retreat"]=new(619,605),
        ["keep-down"]=new(598,621),["keep-back"]=new(608,598),
        ["shake-toggle"]=new(609,609,null,new(598,603)),
        ["slide-toggle"]=new(621,621,null,new(598,605)),
        ["switch"]=new(604,621,null,new(598,604)),
        ["slide-down"]=new(605,609),["slide-back"]=new(609,605),
        ["renew"]=new(621,621,new(594,607),new(594,607)),
        ["renew-back"]=new(621,621,new(594,608)),
        ["at-return"]=new(621,621,null,new(603,610)),
        ["off-return"]=new(610,610,null,new(598,605)),
        ["brake"]=new(611,598),["short"]=new(607,607,new(596,600))
    };
    internal int FirstRejected=>Enumerable.Range(591,30)
        .First(t=>Held(t,BackUp,Back)!=Held(t,DownUp,Down) ||
            t==Back?.Press || t==Down?.Press);

    private static bool Held(int t,int lift,SourceGuardGap? gap)=>
        t>=591 && t<lift && (gap==null || t<gap.Lift || t>=gap.Press);

    internal FrameInput Keys(int t,int seat)
    {
        var input=new LowCase(0).Keys(t,seat);
        var back=seat==0?InputBits.Left:InputBits.Right;
        int extra=DownUp<=610?Math.Max(0,BackUp-611):0;
        var direction=(Held(t,BackUp,Back)?back:0)|(Held(t,DownUp,Down)?InputBits.Down:0);
        if(t>=660 && t<660+extra)direction=seat==0?InputBits.Right:InputBits.Left;
        return new(t,input.Player1|(seat==0?direction:0),input.Player2|(seat==1?direction:0));
    }
}
