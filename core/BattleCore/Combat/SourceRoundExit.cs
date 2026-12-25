using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>Content budget, independently bounded by the runtime; not a character-specific timer.</summary>
public sealed record SourceRoundExitPolicy
{
    public const int MaximumContentTicks=3600,StallTicks=240;
    public int NominalTicks {get;}
    public int MaximumTicks {get;}
    public int FadeTicks {get;}
    public int SkipAfterTicks {get;}
    public SourceRoundExitPolicy(int nominalTicks,int maximumTicks,int fadeTicks,int skipAfterTicks=-1)
    {
        if(nominalTicks<0 || maximumTicks is <1 or >MaximumContentTicks || fadeTicks is <1 or >120 ||
            nominalTicks+fadeTicks>=maximumTicks || skipAfterTicks < -1 || skipAfterTicks>=maximumTicks)
            throw new ArgumentException("Invalid finite source round exit policy.");
        NominalTicks=nominalTicks;MaximumTicks=maximumTicks;FadeTicks=fadeTicks;SkipAfterTicks=skipAfterTicks;
    }
}
public enum SourceRoundExitCause { ContentComplete, ButtonSkip }
public sealed record SourceRoundAssertions(int Frame,bool RoundNotOver,bool RoundNotSkip);

/// <summary>Age of the two team sides, separate from the current actor and score.</summary>
internal readonly record struct SourceTeamRoundAges(int P1,int P2)
{
    internal int ForSeat(int seat)=>seat switch {0=>P1,1=>P2,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
}

/// <summary>Rules at round entry. MatchOver is a projected verdict, never a premature score write.</summary>
public readonly record struct SourceMatchContext(int RoundNumber,int P1Wins,int P2Wins,int RoundsToWin,int MaxRounds)
{
    // Only an authoritative match supplies these. A standalone round number
    // or an unrelated match selector does not establish team-side age.
    internal SourceTeamRoundAges? TeamRoundAges {get;init;}
    internal SourceEntryLifeRules? EntryLifeRules {get;init;}
    internal SourceOpeningTimeline? NativeOpeningPlan {get;init;}
    /// <summary>Authoritative initial source clock plus prior committed round ticks.
    /// The caller may supply a measured original screenpack origin, never infer it
    /// from a source literal. Null has no exact GameTime lease.</summary>
    public int? SourceGameTimeBase {get;init;}
    public bool WillEnd(RoundOutcome outcome)=>RoundNumber>=MaxRounds ||
        P1Wins+(outcome==RoundOutcome.P1Win?1:0)>=RoundsToWin || P2Wins+(outcome==RoundOutcome.P2Win?1:0)>=RoundsToWin;
    public void Validate()
    {
        if(NativeOpeningPlan is {} opening){
            opening.ValidateHeader();
            if(!opening.NativeRootExecution || TeamRoundAges is not {} openingAges || opening.RoundNumber!=RoundNumber ||
                opening.P1RoundsExisted!=openingAges.P1 || opening.P2RoundsExisted!=openingAges.P2)
                throw new ArgumentException("Native opening schedule does not belong to this authoritative match context.");
        }
        if(SourceGameTimeBase is <0 || RoundNumber is <1 or >15 || RoundsToWin is <1 or >15 || MaxRounds< RoundNumber || MaxRounds<RoundsToWin || MaxRounds>15 ||
            P1Wins<0 || P2Wins<0 || P1Wins>=RoundsToWin || P2Wins>=RoundsToWin || P1Wins+P2Wins>=RoundNumber || TeamRoundAges is {} ages &&
            (ages.P1!=RoundNumber-1 || ages.P2!=RoundNumber-1))
            throw new ArgumentException("Invalid match context for a source verdict.");
    }
}

/// <summary>Authoritative phase clock. Freeze never increases content time, but cannot suspend the watchdog.</summary>
public sealed record SourceRoundExitClock(int ActiveTicks,int LastProgressFrame,int? FadeTick,bool SkipHeld,
    bool MatchOver,SourceRoundExitCause? Cause=null)
{
    public static SourceRoundExitClock Begin(int frame,bool matchOver)=>new(0,frame,null,false,matchOver);
    public (SourceRoundExitClock Clock,bool Finished) Advance(int frame,bool progress,bool contentReady,
        SourceRoundAssertions? assertions,bool skipHeld,SourceRoundExitPolicy policy)
    {
        if(frame-LastProgressFrame>=SourceRoundExitPolicy.StallTicks || ActiveTicks>=policy.MaximumTicks)return(this,true);
        if(!progress)return(this,false);
        var next=this with{ActiveTicks=ActiveTicks+1,LastProgressFrame=frame,SkipHeld=skipHeld};
        if(FadeTick is int fade){next=next with{FadeTick=fade+1};return(next,fade+1>=policy.FadeTicks);}
        bool asserted=assertions?.Frame==frame;
        bool skip=policy.SkipAfterTicks>=0 && next.ActiveTicks>=policy.SkipAfterTicks && skipHeld && !SkipHeld && !(asserted && assertions!.RoundNotSkip);
        bool done=next.ActiveTicks>=policy.NominalTicks && contentReady && !(asserted && assertions!.RoundNotOver);
        if(skip || done)next=next with{FadeTick=0,Cause=skip?SourceRoundExitCause.ButtonSkip:SourceRoundExitCause.ContentComplete};
        return(next,false);
    }
    internal void Validate(int frame,int start,SourceRoundExitPolicy? policy=null)
    {
        if(ActiveTicks<0 || ActiveTicks>SourceRoundExitPolicy.MaximumContentTicks || ActiveTicks>frame-start ||
            LastProgressFrame<start || LastProgressFrame>=frame || FadeTick is <0 or >120 ||
            FadeTick.HasValue!=Cause.HasValue || Cause.HasValue && !Enum.IsDefined(Cause.Value) ||
            policy is not null && (ActiveTicks>policy.MaximumTicks || FadeTick>=policy.FadeTicks))
            throw new ArgumentException("Invalid source round exit checkpoint clock.");
    }
}
