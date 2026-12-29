using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Combat;

internal sealed record LowCase(int Hold,int Retreat=0)
{
    internal static Dictionary<string,LowCase> All {get;}=new()
    {
        ["shake"]=new(7),["edge"]=new(12),["first"]=new(13),["slide"]=new(16),
        ["held"]=new(30),["reach"]=new(7,8),["hit"]=new(0),["outside"]=new(0,8)
    };

    internal FrameInput Keys(int t,int seat)
    {
        var forward=seat==0?InputBits.Right:InputBits.Left;
        var back=seat==0?InputBits.Left:InputBits.Right;
        var k=t>=591 && t<591+Hold?back|InputBits.Down:
            t>=645 && t<660+(Hold>0?Retreat:0)?forward:t==680?InputBits.LightPunch:0;
        var peer=t>=535 && t<535+Retreat?forward:t switch
        {
            589=>InputBits.Down,590=>InputBits.Down|InputBits.LightPunch,
            735=>InputBits.LightPunch,_=>InputBits.None
        };
        return new(t,seat==0?k:peer,seat==0?peer:k);
    }
}
