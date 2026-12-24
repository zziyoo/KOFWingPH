using System.Numerics;

namespace NewKOF.BattleCore.Numerics;

/// <summary>Finite IEEE 754 binary32 operations, rounded with integer arithmetic.
/// Source objects opt in explicitly. Native fighter arithmetic is unchanged.</summary>
public static class SourceFloat32
{
    public static bool Finite(uint bits)=>(bits&0x7f800000)!=0x7f800000;
    public static uint Negate(uint bits)=>bits^0x80000000;
    private static (BigInteger Value,int Exponent) Decode(uint bits)
    {
        if(!Finite(bits))throw new ArgumentException("Non-finite source motion.");
        int e=(int)(bits>>23&255);
        BigInteger m=(bits&0x7fffff)+(e==0?0:0x800000);
        return((bits>>31)==0?m:-m,e==0?-149:e-150);
    }
    private static BigInteger RoundedShift(BigInteger n,int shift)
    {
        if(shift<=0)return n<<-shift;
        var q=n>>shift;var remainder=n-(q<<shift);var half=BigInteger.One<<(shift-1);
        return remainder>half || remainder==half && !q.IsEven?q+1:q;
    }
    private static uint Pack(BigInteger value,int exponent,bool negativeZero=false)
    {
        uint sign=value.Sign<0 || value.IsZero && negativeZero?0x80000000u:0;
        value=BigInteger.Abs(value);
        if(value.IsZero)return sign;
        int shift=Math.Max((int)value.GetBitLength()-24,-149-exponent);
        value=RoundedShift(value,shift);exponent+=shift;
        if(value.IsZero)return sign;
        if(value>=0x1000000){value>>=1;exponent++;}
        if(exponent==-149 && value<0x800000)return sign|(uint)value;
        // Exact results can have fewer than 24 significant bits.
        while(value<0x800000){value<<=1;exponent--;}
        int biased=exponent+150;
        if(biased>=255)throw new OverflowException("Source binary32 motion overflow.");
        if(biased<=0)throw new InvalidOperationException("Invalid subnormal source result.");
        return sign|((uint)biased<<23)|((uint)value&0x7fffff);
    }
    public static uint Add(uint left,uint right)
    {
        var a=Decode(left);var b=Decode(right);int e=Math.Min(a.Exponent,b.Exponent);
        return Pack((a.Value<<(a.Exponent-e))+(b.Value<<(b.Exponent-e)),e,left==0x80000000 && right==0x80000000);
    }
    public static uint Multiply(uint left,uint right)
    {
        var a=Decode(left);var b=Decode(right);
        return Pack(a.Value*b.Value,a.Exponent+b.Exponent,((left^right)>>31)!=0);
    }
    public static uint FromFixed(FixedPoint value)=>Pack(value.RawValue,-16);
    public static FixedPoint Project(uint bits)
    {
        var (v,e)=Decode(bits);var n=RoundedShift(BigInteger.Abs(v),-e-16);
        if(v.Sign<0)n=-n;
        return FixedPoint.FromRaw(checked((long)n));
    }
    public static int Sign(uint bits)
    {
        Decode(bits);
        return (bits&0x7fffffff)==0?0:(bits>>31)==0?1:-1;
    }
    public static int Compare(uint a,uint b)
    {
        Decode(a);Decode(b);
        if((a&0x7fffffff)==0 && (b&0x7fffffff)==0)return 0;
        uint Ordered(uint bits)=>(bits>>31)==0?bits|0x80000000:~bits;
        return Ordered(a).CompareTo(Ordered(b));
    }
    // Fixed source rdDistX: unbound equal-scale two actors, with the exact
    // binary32 epsilon before optional legacy truncation. No target selection.
    internal static bool RelativeXBehind(uint sourceX,uint opponentX,int facingSign,bool legacy=false)
    {
        if(facingSign is not (-1 or 1))throw new ArgumentException("Invalid source facing.");
        uint relative=Add(opponentX,Negate(sourceX));
        if(facingSign<0)relative=Negate(relative);
        return Compare(relative,legacy?0xbf800000u:0xb8d1b717u)<=0;
    }
    public static void Bound(uint bits,uint maximumMagnitude)
    {
        if(!Finite(bits) || (bits&0x7fffffff)>maximumMagnitude)throw new ArgumentException("Source motion exceeds its finite domain.");
    }
}
