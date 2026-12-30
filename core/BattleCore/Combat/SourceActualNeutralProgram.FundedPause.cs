using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal bool HasRecoverySlots {get;private set;}

    public static (SourceActualNeutralProgram Subject,SourceActualNeutralProgram Peer)
        ParseRecoverySlotSession(byte[] pair,byte[] subject,byte[] peer,byte[] cast,byte[] recovery,
            byte[] session,byte[] commands,byte[] product,byte[] bodies,int initialPower)
    {
        var (a,b)=ParseFundedPauseSession(pair,subject,peer,cast,recovery,session,commands,product,bodies,initialPower);
        a.HasRecoverySlots=b.HasRecoverySlots=true;
        return (a,b);
    }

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
            // A thawed slot continues the current reaction. Its active
            // clock advances again while the count of skipped slots stops.
            int resumed=Math.Max(0,age-duration);
            if(resumed>=window.OverlapSlots || next!=cast.Press+1+resumed ||
               window.Skipped!=Math.Min(age,duration) ||
               a.Power!=PriorPower(a)+hit.AttackPower-1000)
                throw new ArgumentException("Stale or unfunded paused reaction.");
        }
        else if(next<cast.Press-window.OverlapSlots || next>cast.Press+window.OverlapSlots ||
                window.Skipped!=(next>cast.Press?duration:0) || window.Exit!=next+window.Skipped ||
                age<=duration+window.OverlapSlots && (b.State!=0 || b.PreviousState!=5001 ||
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
        a=a with{Signals=null,PrecedingHelper=null,Session=null};
        b=b with{Signals=null,PrecedingHelper=null,Hit=null,Session=null};
    }
}
