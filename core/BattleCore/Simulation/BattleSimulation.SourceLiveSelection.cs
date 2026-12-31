using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    /// <summary>Read real committed standing roots for source CMD evaluation.
    /// No positive-state execution, native observations, or unproved domains
    /// are inserted into the snapshot. A general pre--1 scheduler must still
    /// attach the selector at its post-global boundary.</summary>
    public SourceRouteFacts ReadStandingSourceRouteFacts(BattleState state,int seat,SourceCommandBank bank)
    {
        if(seat is not (0 or 1)||_ownedBattle is not {} source||state.SourceObjects!=null||state.Projectiles.Count!=0||state.Round.IsFinished)
            throw new ArgumentException("Not an admitted standing source round.");
        state.ValidateActualNeutralHost();
        source.ValidateMatch(state.Fighter(0).SourceActualNeutralHost!,state.Fighter(1).SourceActualNeutralHost!);
        var lhs=source.LiveStandingActor(state.Fighter(seat));var rhs=source.LiveStandingActor(state.Fighter(1-seat));
        if(lhs.Round.Foreign!=(_foreignSeat==seat)||rhs.Round.Foreign!=(_foreignSeat==1-seat))throw new ArgumentException("Source seat ownership mismatch.");
        return SourceLiveRouteFacts.Build(bank,lhs,rhs,2,false);
    }
}
