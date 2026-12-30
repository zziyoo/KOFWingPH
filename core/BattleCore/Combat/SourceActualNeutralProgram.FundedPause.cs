using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    // The source superpause writes a complemented buffer during action.
    // Prepare consumes it next tick. Movetime belongs only to the caster.
    private void ValidatePauseWindow(SourcePublicCast cast,SourceFundingWindow window,int frame,
        SourceActualHit hit,SourceActualNeutralFrame a,SourceActualNeutralFrame b)
    {
        var controller=_cast!.States[2000].GetProperty("controllers").EnumerateArray()
            .Single(c=>CastBody.Field(c,"kind")=="superpause").GetProperty("effect");
        int duration=CastBody.Int(controller,"time"),movement=CastBody.Int(controller,"movetime");
        int age=frame-1-cast.Press;
        if(age<=duration+1 && (cast.Buffer!=(age==0?~duration:duration) ||
           cast.Pause!=(age==0?0:duration+1-age) || cast.MoveTime!=Math.Max(0,movement-age) ||
           a.State!=2000 || a.Time!=age+1 || a.AirTime!=a.Time))
            throw new ArgumentException("Funded source pause clock drift.");

        // Count disabled slots only while 5001 still owns the reaction.
        // ActiveTicks excludes the terminal action that requests standing.
        int next=hit.Boundary.Frame+hit.Clock.ActiveTicks+1;
        if(cast.Chain!.FundingSuspended)
        {
            if(next!=cast.Press+1 || age>duration || window.Skipped!=age ||
               a.Power!=PriorPower(a)+hit.AttackPower-1000)
                throw new ArgumentException("Stale or unfunded paused reaction.");
        }
        else if(next<cast.Press-1 || next>cast.Press+1 ||
                window.Skipped!=(next>cast.Press?duration:0) || window.Exit!=next+window.Skipped ||
                age<=duration+1 && (b.State!=0 || b.PreviousState!=5001 ||
                    b.Time!=1+cast.Press-next+Math.Max(0,age-duration) ||
                    b.Animation!=0 || b.AirTime!=b.Time || b.VelocityX!=0))
            throw new ArgumentException("Return outside the proven funding overlap.");
    }

    private static void ArchiveFunding(SourceActualNeutralProgram first,SourceActualNeutralProgram second,
        SourceActualNeutralPair pair,ref SourceActualNeutralFrame a,ref SourceActualNeutralFrame b,
        ref SourcePublicCast cast,SourceActualHit completed)
    {
        ValidateMixedCompleted(first,second,pair,completed,false);
        var chain=cast.Chain!;
        cast=cast with{Chain=chain with{Funding=chain.Funding! with{Receipt=completed}}};
        a=a with{Signals=null,PrecedingHelper=null};
        b=b with{Signals=null,PrecedingHelper=null,Hit=null};
    }
}
