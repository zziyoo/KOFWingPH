using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>The bounded timeline supplied by an actual pre-fight host, not a general RoundState setter.</summary>
public sealed record SourceOpeningTimeline(int PreIntroTicks,int IntroTicks,int RoundNumber,int P1RoundsExisted,int P2RoundsExisted)
{
    internal const int MaxPreIntroTicks=120, MaxIntroTicks=11, MaxOrderedIntroTicks=480;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OrderedRetirement {get;init;}
    // Native opening retains its schedule as a completed host receipt through
    // the live round; legacy palette pre-intro snapshots keep their old shape.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NativeRootExecution {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P1NativeOpeningState {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P2NativeOpeningState {get;init;}
    internal bool DistinctNativeState=>P1NativeOpeningState!=0 || P2NativeOpeningState!=0;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? P1NativeExitTick {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? P2NativeExitTick {get;init;}
    internal bool HasAuthoredEarlyExit=>P1NativeExitTick.HasValue || P2NativeExitTick.HasValue;
    internal int? NativeExitForSeat(int seat)=>seat switch {0=>P1NativeExitTick,1=>P2NativeExitTick,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    internal (int State,int Entry) ExpectedNativeCursor(int seat,int frame)=>
        NativeExitForSeat(seat) is int tick && frame>tick?(0,tick):(NativeStateForSeat(seat),0);

    internal int NativeStateForSeat(int seat)=>seat switch {0=>P1NativeOpeningState,1=>P2NativeOpeningState,_=>throw new ArgumentOutOfRangeException(nameof(seat))};

    internal int TotalTicks=>PreIntroTicks+IntroTicks;
    internal int PhaseAt(int frame)=>frame<PreIntroTicks?0:1;

    internal void ValidateHeader()
    {
        if(PreIntroTicks is <0 or >MaxPreIntroTicks || IntroTicks<0 || IntroTicks>(OrderedRetirement||NativeRootExecution?MaxOrderedIntroTicks:MaxIntroTicks) ||
           TotalTicks<1 || RoundNumber is <1 or >15 || P1RoundsExisted!=RoundNumber-1 || P2RoundsExisted!=RoundNumber-1 ||
           (RoundNumber==1||NativeRootExecution) && PreIntroTicks==0 || NativeRootExecution && OrderedRetirement ||
           !NativeRootExecution && DistinctNativeState || P1NativeOpeningState is <0 or >9_999_999 or 5900 ||
           P2NativeOpeningState is <0 or >9_999_999 or 5900 ||
           HasAuthoredEarlyExit && !NativeRootExecution || P1NativeExitTick.HasValue && P1NativeOpeningState==0 ||
           P2NativeExitTick.HasValue && P2NativeOpeningState==0 || P1NativeExitTick is <0 or >3600 || P2NativeExitTick is <0 or >3600)
            throw new ArgumentException("Invalid bounded source opening host header.");
    }
    internal void Validate(BattleState state)
    {
        ValidateHeader();
        if(NativeRootExecution && state.Frame>TotalTicks){
            if(state.SourceObjects?.RootVariables is null || state.Fighters.Any(f=>f.PendingNativeRoundAir.HasValue))
                throw new ArgumentException("Completed native opening needs its retained root provider and completed entry.");
            return; // live battle may now own motion, attacks, KO and objects
        }
        if(state.Frame>TotalTicks || state.SourceObjects?.RootVariables is null || state.Round.IsFinished || state.RoundOutro.IsActive ||
           state.RoundTimerRemainingFrames==0 || state.Projectiles.Count!=0 || state.PendingThrow is not null || state.ThrowLock is not null ||
           state.ScriptedPause.IsActive || state.SuperPause.IsActive ||
           state.Fighters.Any(f=>f.Health<=0 || f.LogicState!=FighterLogicState.Standing || f.HitstopRemainingFrames>0 ||
               !NativeRootExecution && f.SourceNeutral is not null || f.SourceAction is not null || f.MoveId is not null ||
               f.VelocityX!=FixedPoint.Zero || f.VelocityY!=FixedPoint.Zero ||
               f.SourceVelocityX!=FixedPoint.Zero || f.SourceVelocityY!=FixedPoint.Zero))
            throw new ArgumentException("Source pre-intro requires its authoritative bounded team opening timeline and untouched roots.");
        if(NativeRootExecution && (state.SourceObjects.Instances.Count!=0 || state.TargetAcquisitions is not null ||
            state.SourceTargets is not null || state.SourceTargetedBy is not null || state.SourceTargetRoundSerial.HasValue || state.SourceTargetSelection.HasValue ||
            state.Fighters.Select((f,seat)=>f.PositionY!=FixedPoint.Zero || f.MaxModeRemainingFrames!=0 ||
                (state.Frame==0 ? !f.PendingNativeRoundAir.HasValue || f.SourceNeutral is not null :
                    f.PendingNativeRoundAir.HasValue || f.SourceNeutral is not {} neutral ||
                    (neutral.State,neutral.EntryFrame)!=ExpectedNativeCursor(seat,state.Frame) ||
                    neutral.Ticks!=state.Frame-neutral.EntryFrame)).Any(invalid=>invalid)))
            throw new ArgumentException("Native opening requires its actual immobile authored cursor and no other live domain.");
    }
}
