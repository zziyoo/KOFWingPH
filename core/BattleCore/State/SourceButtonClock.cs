namespace NewKOF.BattleCore.State;

/// <summary>Independent clock banks: four bare buttons, two character constants and
/// three switch pairs. A seven-frame meter is positive for width W exactly above 7-W.
/// A fresh physical edge can refresh it even when its countdown is stopped.</summary>
public readonly record struct SourceButtonClock(uint Hit,uint PauseEnd,uint Both)
{
    internal bool Valid=>ValidWord(Hit,7)&&ValidWord(PauseEnd,7)&&ValidWord(Both,8);
    private static bool ValidWord(uint word,int bound){
        for(int i=0;i<8;i++,word>>=4)if((word&15)>bound)return false;
        return true;
    }
    internal int Query(int button,int width,int flags,int gate){
        uint word=flags switch{1=>Hit,2=>PauseEnd,3=>Both,_=>throw new ArgumentOutOfRangeException(nameof(flags))};
        return ((word>>(4*(button+4*gate)))&15)>7-width?1:0;
    }
    internal SourceButtonClock Sample(uint edges,bool hitstop,bool pauseEnd){
        uint Next(uint old,int flags){
            uint result=0;
            for(int gate=0;gate<2;gate++){
                bool hp=hitstop && gate!=0;
                bool hold=(hp && (flags&1)!=0)||(pauseEnd && (flags&2)!=0);
                int onPress=7+(flags==3 && (hp||pauseEnd)?1:0);
                for(int b=0;b<4;b++){
                    int shift=4*(b+4*gate), prior=(int)((old>>shift)&15);
                    int n=hold?prior:Math.Max(0,prior-1);
                    if((edges&(1u<<b))!=0)n=Math.Max(n,onPress);
                    result|=(uint)n<<shift;
                }
            }
            return result;
        }
        return new(Next(Hit,1),Next(PauseEnd,2),Next(Both,3));
    }
}
