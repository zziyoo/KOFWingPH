namespace NewKOF.BattleCore.Combat;

/// <summary>Last local native DefenceMulSet. The source host applies the factor at the
/// native final-defense update boundary, not retroactively to an already settled hit.</summary>
public readonly record struct SourceRootDefense(float CustomDefense,bool OnHitOnly)
{
    public bool Valid=>float.IsFinite(CustomDefense)&&CustomDefense>0;
    public static SourceRootDefense FromNative(float value,bool reciprocal,bool onHit)
        =>new(reciprocal?1f/value:value,onHit);
    public double FinalDefense(int defenseBase,float superDefense,float fallDefense,string moveType)
    {
        if(!Valid||defenseBase<=0||!float.IsFinite(superDefense)||superDefense<=0||
            !float.IsFinite(fallDefense)||fallDefense<=0||moveType is not ("I" or "A" or "H"))
            throw new ArgumentException("Unproved native defense inputs.");
        float active=OnHitOnly&&moveType!="H"?1f:CustomDefense;
        float final=((float)defenseBase*active*superDefense*fallDefense)/100f;
        if(!float.IsFinite(final)||final<=0)throw new ArgumentException("Invalid native final defense.");
        return final;
    }
}
