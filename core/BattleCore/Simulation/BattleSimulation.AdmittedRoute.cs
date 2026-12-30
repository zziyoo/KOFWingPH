using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    private SourceAdmittedRouteProgram? _admittedRouteProgram {get;init;}
    private SourceAdmittedRouteEntry? _admittedRouteRoot {get;init;}
    private int _admittedRouteSeat {get;init;}

    /// <summary>Explicit proof-only simulator using an admitted package and
    /// fixed initial source facts. It is not the normal match/roster host.</summary>
    public static BattleSimulation ForAdmittedRoute(SourceAdmittedRouteProgram program,SourceAdmittedRouteEntry root,int attackerSeat)
    {
        ArgumentNullException.ThrowIfNull(program);
        if(attackerSeat is not (0 or 1))throw new ArgumentException("Invalid admitted attacker seat.");
        program.Start(root);
        return new BattleSimulation(stage:new StageDefinition(FixedPoint.FromInt(-160),FixedPoint.FromInt(160),FixedPoint.Zero,FixedPoint.Zero),manageSourceTargets:false)
        {_admittedRouteProgram=program,_admittedRouteRoot=root,_admittedRouteSeat=attackerSeat};
    }
    public BattleState CreateAdmittedRouteStart()
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root)
            throw new ArgumentException("No admitted route installed.");
        return new SourceAdmittedRouteHostState(_admittedRouteSeat,program.Start(root).Snapshot).Project();
    }
    public BattleState ReadAdmittedRouteCheckpoint(ReadOnlySpan<byte> bytes)
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root)
            throw new ArgumentException("An explicit source package and trusted root are required.");
        var host=SourceAdmittedRouteHostState.ReadCheckpoint(bytes);
        if(host.AttackerSeat!=_admittedRouteSeat)throw new ArgumentException("Admitted route seat mismatch.");
        var restored=program.Restore(root,host.Receipt);
        return new SourceAdmittedRouteHostState(_admittedRouteSeat,restored.Snapshot).Project();
    }
    private BattleStepResult StepAdmittedRoute(BattleState state,FrameInput input)
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root||
            state.SourceAdmittedRoute is not {} host||host.AttackerSeat!=_admittedRouteSeat||state.Frame!=input.Frame)
            throw new ArgumentException("Admitted route host/frame mismatch.");
        SourceAdmittedRouteHostState.ValidateProjection(state);
        // Pure BattleSimulation.Step: replay the immutable receipt into a
        // temporary session. No session state is cached past this candidate.
        var session=program.Restore(root,host.Receipt);
        var next=session.Step((int)input.ForPlayer(_admittedRouteSeat),(int)input.ForPlayer(1-_admittedRouteSeat));
        var candidate=new SourceAdmittedRouteHostState(_admittedRouteSeat,next).Project();
        return new BattleStepResult(state.Frame,candidate.Frame,input,candidate);
    }
}
