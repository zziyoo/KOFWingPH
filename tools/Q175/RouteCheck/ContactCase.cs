using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

internal sealed record ContactCase(int Steps,int Up,int X=0,int Retake=0,int FinalUp=0)
{
    internal static Dictionary<string,ContactCase> All {get;}=new()
    {
        ["before"]=new(10,591),["before-far"]=new(0,591),
        ["on"]=new(10,592,610),["on-short"]=new(10,592,609),
        ["on-late"]=new(10,592,611),["on-nine"]=new(9,592,610),
        ["on-far"]=new(0,592,610),
        ["after"]=new(10,593,610),["hold"]=new(10,610,610),
        ["renew"]=new(10,592,610,603,610),["renew-late"]=new(10,592,611,606,611),
        ["renew-far"]=new(9,592,610,608,610),["whiff"]=new(-9,592)
    };

    internal bool Before=>Up==591;
    internal bool Miss=>Steps<0;
    internal int OldBoundary=>Miss?589:Before?590:Up==592?592:-1;
    internal ReversalCase? Reply=>X==0?null:new(Steps,X,591,Retake==0?Up:FinalUp);

    internal FrameInput Keys(int t,int seat)
    {
        var input=new LowCase(0,Math.Max(0,-Steps)).Keys(t,seat);
        var extra=t>=535 && t<535+Steps?(seat==0?InputBits.Right:InputBits.Left):
            t==X && X>0?InputBits.LightPunch:
            t>=(Before?590:591) && t<Up || t>=Retake && t<FinalUp?
                (seat==0?InputBits.Left:InputBits.Right):0;
        return new(t,input.Player1|(seat==0?extra:0),input.Player2|(seat==1?extra:0));
    }
}
