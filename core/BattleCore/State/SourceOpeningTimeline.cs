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
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool P1NativeExitOnAnimEnd {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool P2NativeExitOnAnimEnd {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P1NativeExitTarget {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P2NativeExitTarget {get;init;}
    internal bool HasPositiveSuccessor=>P1NativeExitTarget!=0||P2NativeExitTarget!=0;
    internal int NativeExitTargetForSeat(int seat)=>seat switch {0=>P1NativeExitTarget,1=>P2NativeExitTarget,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? P1NativeBranchTick {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? P2NativeBranchTick {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P1NativeBranchCount {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int P2NativeBranchCount {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool P1NativeBranchReturns {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool P2NativeBranchReturns {get;init;}
    internal bool HasNativeBranchReturns=>P1NativeBranchReturns||P2NativeBranchReturns;
    internal bool NativeBranchReturnsForSeat(int seat)=>seat switch {0=>P1NativeBranchReturns,1=>P2NativeBranchReturns,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    internal bool HasNativeBranches=>P1NativeBranchTick.HasValue||P2NativeBranchTick.HasValue;
    internal int? NativeBranchTickForSeat(int seat)=>seat switch {0=>P1NativeBranchTick,1=>P2NativeBranchTick,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    internal int NativeBranchCountForSeat(int seat)=>seat switch {0=>P1NativeBranchCount,1=>P2NativeBranchCount,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    private bool ValidNativeBranches(int seat){
        var tick=NativeBranchTickForSeat(seat);int count=NativeBranchCountForSeat(seat);
        return tick.HasValue?NativeRootExecution&&tick is >=0 and <=3600&&count is >=2 and <=16&&
            NativeStateForSeat(seat)!=0&&!NativeExitForSeat(seat).HasValue&&!NativeAnimEndForSeat(seat)&&NativeExitTargetForSeat(seat)==0:count==0&&!NativeBranchReturnsForSeat(seat);
    }
    internal bool HasAnimationEndExit=>P1NativeExitOnAnimEnd || P2NativeExitOnAnimEnd;
    internal bool NativeAnimEndForSeat(int seat)=>seat switch {0=>P1NativeExitOnAnimEnd,1=>P2NativeExitOnAnimEnd,_=>throw new ArgumentOutOfRangeException(nameof(seat))};

    internal int? NativeExitForSeat(int seat)=>seat switch {0=>P1NativeExitTick,1=>P2NativeExitTick,_=>throw new ArgumentOutOfRangeException(nameof(seat))};
    internal (int State,int Entry) ExpectedNativeCursor(int seat,int frame)=>
        NativeExitForSeat(seat) is int tick && frame>tick?(NativeExitTargetForSeat(seat),tick):(NativeStateForSeat(seat),0);

    internal int NativeStateForSeat(int seat)=>seat switch {0=>P1NativeOpeningState,1=>P2NativeOpeningState,_=>throw new ArgumentOutOfRangeException(nameof(seat))};

    internal int TotalTicks=>PreIntroTicks+IntroTicks;
    internal int PhaseAt(int frame)=>frame<PreIntroTicks?0:1;

    internal void ValidateHeader()
    {
        if(!ValidNativeBranches(0)||!ValidNativeBranches(1)||PreIntroTicks is <0 or >MaxPreIntroTicks || IntroTicks<0 || IntroTicks>(OrderedRetirement||NativeRootExecution?MaxOrderedIntroTicks:MaxIntroTicks) ||
           TotalTicks<1 || RoundNumber is <1 or >15 || P1RoundsExisted!=RoundNumber-1 || P2RoundsExisted!=RoundNumber-1 ||
           (RoundNumber==1||NativeRootExecution) && PreIntroTicks==0 || NativeRootExecution && OrderedRetirement ||
           !NativeRootExecution && DistinctNativeState || P1NativeOpeningState is <0 or >9_999_999 or 5900 ||
           P2NativeOpeningState is <0 or >9_999_999 or 5900 ||
           HasAuthoredEarlyExit && !NativeRootExecution || P1NativeExitTick.HasValue && P1NativeOpeningState==0 ||
           P2NativeExitTick.HasValue && P2NativeOpeningState==0 || P1NativeExitTick is <0 or >3600 || P2NativeExitTick is <0 or >3600 ||
           HasPositiveSuccessor&&!NativeRootExecution ||
           P1NativeExitTarget is <0 or >9_999_999 or 5900 || P2NativeExitTarget is <0 or >9_999_999 or 5900 ||
           P1NativeExitTarget!=0&&(P1NativeExitTarget==P1NativeOpeningState||(!P1NativeExitTick.HasValue&&!P1NativeExitOnAnimEnd)) ||
           P2NativeExitTarget!=0&&(P2NativeExitTarget==P2NativeOpeningState||(!P2NativeExitTick.HasValue&&!P2NativeExitOnAnimEnd)) ||
           HasAnimationEndExit&&!NativeRootExecution || P1NativeExitOnAnimEnd&&(P1NativeOpeningState==0||P1NativeExitTick.HasValue) ||
           P2NativeExitOnAnimEnd&&(P2NativeOpeningState==0||P2NativeExitTick.HasValue))
            throw new ArgumentException("Invalid bounded source opening host header.");
    }
    private bool MatchesOpeningCursor(FighterState f,int seat,int frame)
    {
        if(frame==0)return f.PendingNativeRoundAir.HasValue && f.SourceNeutral is null;
        if(f.PendingNativeRoundAir.HasValue || f.SourceNeutral is not {} n || n.Ticks!=frame-n.EntryFrame)return false;
        if(NativeBranchTickForSeat(seat) is int tick){
            if(n.NativeOpeningExitReceipt is not null)return false;
            if(frame<=tick)return n.State==NativeStateForSeat(seat)&&n.EntryFrame==0&&n.NativeOpeningBranchReceipt is null;
            return n.NativeOpeningBranchReceipt is {} branch&&branch.FromState==NativeStateForSeat(seat)&&branch.AtFrame==tick&&
                branch.Index<NativeBranchCountForSeat(seat)&&
                (branch.Return is {} terminal?NativeBranchReturnsForSeat(seat)&&n.State==0&&terminal.AtFrame<frame:
                    branch.TargetState==n.State);
        }
        if(n.NativeOpeningBranchReceipt is not null)return false;
        if(!NativeAnimEndForSeat(seat))return n.NativeOpeningExitReceipt is null &&
            (n.State,n.EntryFrame)==ExpectedNativeCursor(seat,frame);
        return n.State==NativeStateForSeat(seat)?n.EntryFrame==0&&n.NativeOpeningExitReceipt is null:
            n.State==NativeExitTargetForSeat(seat)&&n.NativeOpeningExitReceipt is {} receipt&&receipt.AtFrame<frame;
    }

    internal void Validate(BattleState state)
    {
        ValidateHeader();
        for(int seat=0;seat<2;seat++)if(state.Fighter(seat).SourceNeutral?.NativeOpeningExitReceipt is {} receipt &&
            (!NativeRootExecution || !NativeAnimEndForSeat(seat) || receipt.FromState!=NativeStateForSeat(seat) || receipt.AtFrame>=TotalTicks ||
             state.Fighter(seat).SourceNeutral!.State!=NativeExitTargetForSeat(seat) ||
             state.Frame>TotalTicks && NativeExitTargetForSeat(seat)!=0))
            throw new ArgumentException("Animation-end transfer receipt belongs to a different opening host.");

        for(int seat=0;seat<2;seat++)if(state.Fighter(seat).SourceNeutral?.NativeOpeningBranchReceipt is {} branch){
            if(!NativeRootExecution||NativeBranchTickForSeat(seat)!=branch.AtFrame||branch.FromState!=NativeStateForSeat(seat)||
               branch.Index>=NativeBranchCountForSeat(seat)||state.Frame<=branch.AtFrame||
               (branch.Return is {} terminal?
                    !NativeBranchReturnsForSeat(seat)||terminal.AtFrame>=TotalTicks||terminal.AtFrame>=state.Frame:
                    state.Frame>TotalTicks))
                throw new ArgumentException("Native opening branch receipt belongs to a different opening host.");
            // The proved target cannot write the own root bank on transfer.
            // At the immediate commit, verify observed reads against that
            // exact bank before later real global writers may change it.
            if(state.Frame==branch.AtFrame+1 &&
                (state.SourceObjects?.RootVariables is not {} banks||
                 branch.Bank.Any(p=>!banks[seat].TryGetValue(p.Key,out int value)||value!=p.Value)))
                throw new ArgumentException("Native opening branch receipt differs from its committed own bank.");
        }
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
                !MatchesOpeningCursor(f,seat,state.Frame)).Any(invalid=>invalid)))
            throw new ArgumentException("Native opening requires its actual immobile authored cursor and no other live domain.");
    }
}
