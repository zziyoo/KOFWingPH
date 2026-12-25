namespace NewKOF.BattleCore.State;

/// <summary>Exact integer RGB lanes in the bounded, local, static PalFX domain.</summary>
public readonly record struct SourcePaletteRgb(int R,int G,int B)
{
    internal bool Within(int minimum,int maximum)=>R>=minimum && R<=maximum && G>=minimum && G<=maximum && B>=minimum && B<=maximum;
}

/// <summary>Whole replacement definition from one literal PalFX controller.</summary>
public sealed record SourcePaletteLiteral(int Time,SourcePaletteRgb Add,SourcePaletteRgb Mul)
{
    internal void Validate(){
        if(Time is <-1 or >3600 || !Add.Within(-255,255) || !Mul.Within(0,256))
            throw new ArgumentException("Unproved static local PalFX timing or color range.");
    }
}

/// <summary>Committed visible PalFX sample. Null is disabled; Remaining=0 is
/// the last still-visible sample (native refresh precedes timer decrement).
/// This static subset needs no sine/interpolation/old ineffective color data.</summary>
public sealed record SourceLocalPaletteFx(int Remaining,SourcePaletteRgb Add,SourcePaletteRgb Mul)
{
    internal void Validate(){
        if(Remaining is <-1 or >3599 || !Add.Within(-255,255) || !Mul.Within(0,256))
            throw new ArgumentException("Invalid committed source local palette sample.");
    }
    internal static SourceLocalPaletteFx? Advance(SourceLocalPaletteFx? prior,SourcePaletteLiteral? replace)
    {
        if(replace is {} r){
            r.Validate();
            return r.Time==0?null:new(r.Time>0?r.Time-1:r.Time,r.Add,r.Mul);
        }
        if(prior is null || prior.Remaining==0)return null;
        return prior.Remaining<0?prior:prior with {Remaining=prior.Remaining-1};
    }
}
