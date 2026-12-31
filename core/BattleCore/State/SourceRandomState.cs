namespace NewKOF.BattleCore.State;

/// <summary>The match-wide source Random stream. Actor identity and presentation clocks
/// never seed or advance it. A snapshot records the actual current seed and draw count.</summary>
public readonly record struct SourceRandomState(int InitialSeed,int Seed,long Draws)
{
    public static SourceRandomState Begin(int seed)=>new(seed,seed,0);

    public void Validate()
    {
        if(Draws<0 || (Draws==0 ? Seed!=InitialSeed : Seed is <=0 or >=int.MaxValue))
            throw new ArgumentException("Invalid shared source random checkpoint.");
        if(Draws==0)return;
        ulong expected=(ulong)AdvanceSeed(InitialSeed),factor=16807,mod=int.MaxValue;
        for(long exponent=Draws-1;exponent>0;exponent>>=1){
            if((exponent&1)!=0)expected=expected*factor%mod;
            factor=factor*factor%mod;
        }
        if(expected!=(ulong)Seed)throw new ArgumentException("Shared source random position does not match its origin and draw count.");
    }

    // Literal integer arithmetic from the pinned source Random()/Rand(0,999).
    // Division truncates toward zero, including an initially negative seed.
    internal (SourceRandomState State,int Value) Next()
    {
        int next=AdvanceSeed(Seed);
        return (new(InitialSeed,next,checked(Draws+1)),next/(int.MaxValue/1000+1));
    }

    private static int AdvanceSeed(int seed){
        int w=seed/127773;
        int next=checked((seed-w*127773)*16807-w*2836);
        if(next<=0)next+=int.MaxValue-(next==0?1:0);
        return next;
    }
}

/// <summary>One uncommitted simulation transaction. All evaluated actors share this cursor;
/// only its immutable State is committed. Abandoning a failed Step consumes no draws.</summary>
public sealed class SourceRandomFrame
{
    public SourceRandomState State {get;private set;}
    public SourceRandomFrame(SourceRandomState state){state.Validate();State=state;}
    public int Next(){var next=State.Next();State=next.State;return next.Value;}

    public float NextFloat(float x,float y)
    {
        var next=State.Next();State=next.State;
        return x+(float)State.Seed*(y-x)/(float)int.MaxValue;
    }

    /// <summary>Pinned RandI, including reversed/equal and wide signed ranges.
    /// Preserve its int32 division/overflow rules; a singleton still draws once.</summary>
    public int NextRange(int x,int y){
        var next=State.Next();State=next.State;
        int lo=Math.Min(x,y),hi=Math.Max(x,y);
        long span=(long)hi-lo;
        if(span>int.MaxValue)return checked((int)(lo+(long)State.Seed*span/int.MaxValue));
        int width=unchecked((int)span+1);
        int divisor=unchecked(int.MaxValue/width+1);
        return unchecked(lo+State.Seed/divisor);
    }
}
