using System.Runtime.CompilerServices;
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
    private ConditionalWeakTable<BattleState,object>? _admittedRouteCertified {get;init;}
    private static readonly object AdmittedStateToken=new();

    private BattleState CertifyAdmittedState(BattleState state)
    {
        (_admittedRouteCertified??throw new ArgumentException("No admitted route certificate domain.")).Add(state,AdmittedStateToken);
        return state;
    }

    /// <summary>Explicit proof-only simulator using an admitted package and
    /// fixed initial source facts. It is not the normal match/roster host.</summary>
    public static BattleSimulation ForAdmittedRoute(SourceAdmittedRouteProgram program,SourceAdmittedRouteEntry root,int attackerSeat)
    {
        ArgumentNullException.ThrowIfNull(program);
        if(attackerSeat is not (0 or 1))throw new ArgumentException("Invalid admitted attacker seat.");
        program.Start(root);
        return new BattleSimulation(stage:new StageDefinition(FixedPoint.FromInt(-160),FixedPoint.FromInt(160),FixedPoint.Zero,FixedPoint.Zero),manageSourceTargets:false)
        {_admittedRouteProgram=program,_admittedRouteRoot=root,_admittedRouteSeat=attackerSeat,_admittedRouteCertified=new()};
    }
    /// <summary>Load an exact, ordered mixed source package through the same battle host.
    /// Physical seat selection never reverses the semantic owner certificate.</summary>
    public static BattleSimulation ForAdmittedMixedRoute(string packageDirectory,string issuerArchive,string receiverArchive,int issuerSeat,StageDefinition stage)
        => ForMixedOwnedBattle(SourceAdmittedMixedRouteProgram.Load(packageDirectory,issuerArchive,receiverArchive),issuerSeat,stage);
    public BattleState CreateAdmittedRouteStart()
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root)
            throw new ArgumentException("No admitted route installed.");
        return CertifyAdmittedState(new SourceAdmittedRouteHostState(_admittedRouteSeat,program.Start(root).Snapshot).Project());
    }
    public BattleState ReadAdmittedRouteCheckpoint(ReadOnlySpan<byte> bytes)
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root)
            throw new ArgumentException("An explicit source package and trusted root are required.");
        var host=SourceAdmittedRouteHostState.ReadCheckpoint(bytes);
        if(host.AttackerSeat!=_admittedRouteSeat)throw new ArgumentException("Admitted route seat mismatch.");
        var restored=program.Restore(root,host.Receipt);
        return CertifyAdmittedState(new SourceAdmittedRouteHostState(_admittedRouteSeat,restored.Snapshot).Project());
    }
    private BattleStepResult StepAdmittedRoute(BattleState state,FrameInput input)
    {
        if(_admittedRouteProgram is not {} program||_admittedRouteRoot is not {} root||
            state.SourceAdmittedRoute is not {} host||host.AttackerSeat!=_admittedRouteSeat||state.Frame!=input.Frame)
            throw new ArgumentException("Admitted route host/frame mismatch.");
        // Every certified state is an immutable exact object produced by this
        // simulator, package, root and seat. Never certify structural copies.
        // A temporary session is constructed for each Step (including repeated
        // or concurrent calls on the same prior state); no session is cached.
        bool known=_admittedRouteCertified?.TryGetValue(state,out _)==true;
        if(!known)SourceAdmittedRouteHostState.ValidateProjection(state);
        var session=known?program.Resume(root,host.Receipt):program.Restore(root,host.Receipt);
        var next=session.Step((int)input.ForPlayer(_admittedRouteSeat),(int)input.ForPlayer(1-_admittedRouteSeat));
        var candidate=CertifyAdmittedState(new SourceAdmittedRouteHostState(_admittedRouteSeat,next).Project());
        return new BattleStepResult(state.Frame,candidate.Frame,input,candidate);
    }
}
