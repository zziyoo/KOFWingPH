using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

internal sealed record ReversalCase(int Steps,int Press)
{
    internal static Dictionary<string,ReversalCase> All {get;}=
        (from steps in new[]{0,8,9} from press in new[]{609,610,611}
         select new ReversalCase(steps,press)).ToDictionary(x=>$"walk{x.Steps}-x{x.Press}");

    internal FrameInput Keys(int t,int seat)
    {
        var input=new LowCase(Math.Min(610,Press)-591).Keys(t,seat);
        var key=t>=535 && t<535+Steps?(seat==0?InputBits.Right:InputBits.Left):
            t==Press?InputBits.LightPunch:0;
        return new(t,input.Player1|(seat==0?key:0),input.Player2|(seat==1?key:0));
    }
}
