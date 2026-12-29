using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

internal sealed record ReversalCase(int Steps,int Press,int DownUp=0,int BackUp=0)
{
    internal static Dictionary<string,ReversalCase> All {get;}=
        (from steps in new[]{0,8,9} from press in new[]{609,610,611}
         select new ReversalCase(steps,press)).ToDictionary(x=>$"walk{x.Steps}-x{x.Press}");

    internal static Dictionary<string,ReversalCase> Standing {get;}=new()
    {
        ["far"]=new(0,610,591,610),
        ["walk9-x609"]=new(9,609,591,609),["walk9-x610"]=new(9,610,591,610),
        ["walk9-x611"]=new(9,611,591,610),
        ["walk10-x609"]=new(10,609,591,609),["walk10-x610"]=new(10,610,591,610),
        ["walk10-x611"]=new(10,611,591,610),
        ["first-release"]=new(10,610,591,593),["shake-release"]=new(9,610,591,602),
        ["hold-back"]=new(10,611,591,611),
        ["lift"]=new(9,610,598,610),["lift-early"]=new(10,609,598,609),
        ["lift-both"]=new(10,610,598,598),["lift-edge"]=new(10,610,603,608),
        ["lift-hold"]=new(10,611,598,611)
    };
    internal bool Direct=>DownUp==591;
    internal bool Lands=>Steps==(DownUp==0?9:10) && Press>609;
    internal int PriorRejection=>DownUp==0?(Steps==0?Press:589):
        Steps==10?589:DownUp;

    internal FrameInput Keys(int t,int seat)
    {
        var input=new LowCase((DownUp==0?Math.Min(610,Press):DownUp)-591).Keys(t,seat);
        var key=t>=535 && t<535+Steps?(seat==0?InputBits.Right:InputBits.Left):
            t==Press?InputBits.LightPunch:
            t>=DownUp && t<BackUp?(seat==0?InputBits.Left:InputBits.Right):0;
        return new(t,input.Player1|(seat==0?key:0),input.Player2|(seat==1?key:0));
    }
}
