using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>The bounded timeline supplied by an actual pre-fight host, not a general RoundState setter.</summary>
public sealed record SourceOpeningTimeline(int PreIntroTicks,int IntroTicks,int RoundNumber,int P1RoundsExisted,int P2RoundsExisted)
{
    internal const int MaxPreIntroTicks=120, MaxIntroTicks=11, MaxOrderedIntroTicks=480;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OrderedRetirement {get;init;}
    internal int TotalTicks=>PreIntroTicks+IntroTicks;
    internal int PhaseAt(int frame)=>frame<PreIntroTicks?0:1;

    internal void Validate(BattleState state)
    {
        if(PreIntroTicks is <0 or >MaxPreIntroTicks || IntroTicks<0 || IntroTicks>(OrderedRetirement?MaxOrderedIntroTicks:MaxIntroTicks) ||
           TotalTicks<1 || RoundNumber is <1 or >15 || P1RoundsExisted!=RoundNumber-1 ||
           P2RoundsExisted!=RoundNumber-1 || state.Frame>TotalTicks ||
           RoundNumber==1 && PreIntroTicks==0 ||
           state.SourceObjects?.RootVariables is null || state.Round.IsFinished || state.RoundOutro.IsActive ||
           state.RoundTimerRemainingFrames==0 || state.Projectiles.Count!=0 || state.PendingThrow is not null || state.ThrowLock is not null ||
           state.ScriptedPause.IsActive || state.SuperPause.IsActive ||
           state.Fighters.Any(f=>f.Health<=0 || f.LogicState!=FighterLogicState.Standing || f.HitstopRemainingFrames>0 ||
               f.SourceNeutral is not null || f.SourceAction is not null || f.MoveId is not null ||
               f.VelocityX!=FixedPoint.Zero || f.VelocityY!=FixedPoint.Zero ||
               f.SourceVelocityX!=FixedPoint.Zero || f.SourceVelocityY!=FixedPoint.Zero))
            throw new ArgumentException("Source pre-intro requires its authoritative bounded team opening timeline and untouched roots.");
    }
}
