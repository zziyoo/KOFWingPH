using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>
/// The actual state and AIR clocks of a source-controlled root. Coordinates in this record
/// retain source float32 bits. The ordinary FighterState view is Q16.16, Y up, velocity
/// in world space. It never feeds rounded positions back into collision or controllers.
/// </summary>
public sealed record SourceDuelRoot(int Seat, int EntityId, int Owner, int Number, int Previous, int Time,
    bool Pending, bool Control, string Kind, string Move, string Physics, int Animation, int AnimOwner,
    int Element, int Age, int Draw, int Clock, int FacingSign, float X, float Y, float Vx, float Vy,
    int Life, int Power, int Pause, int Contact, int PendingDamage, bool Guarded, bool KO)
{
    internal static FixedPoint Units(float n) => FixedPoint.FromRaw(checked((long)(n * FixedPoint.Scale)));
    internal static string Action(int owner, int state) => FormattableString.Invariant($"source:{owner}:{state}");

    internal FighterState Project() =>
        new FighterState(Seat, 1500, Life, Units(X), Units(-Y), (Facing)FacingSign,
            FighterLogicState.SourceControlled, Move == "A" ? Action(Owner, Number) : null,
            VelocityX: Units(Vx * FacingSign), VelocityY: Units(-Vy),
            LogicStateTicks: Time, HitstopRemainingFrames: Pause, Power: Power) { SourceDuel = this };

    // Imported physics can cross Y=0 for a tick before the landing controller executes.
    // Require the exact projection, including absence of any other action/motion owners.
    internal void Validate(FighterState fighter)
    {
        if (Seat is not (0 or 1) || EntityId != 56 + Seat || Owner is not (0 or 1) ||
            Number < 0 || Time < 0 || Kind is not ("S" or "C" or "A" or "L") ||
            Move is not ("I" or "A" or "H") || Physics is not ("N" or "S" or "C" or "A") ||
            AnimOwner is not (0 or 1) || Animation < 0 || Element < 1 || Age < 0 || Draw < 1 || Clock < 0 ||
            FacingSign is not (1 or -1) || !float.IsFinite(X) || !float.IsFinite(Y) ||
            !float.IsFinite(Vx) || !float.IsFinite(Vy) || Life is < 0 or > 1500 || KO && Life != 0 ||
            Power is < 0 or > FighterState.MaxPower || Pause < 0 || Contact < 0 || PendingDamage < 0 ||
            fighter != Project())
            throw new ArgumentException("Invalid or mixed source duel root.");
    }
}

public sealed partial class BattleSimulation
{
    private readonly SourceDuelProgram? _sourceDuel;

    private BattleSimulation(SourceDuelProgram program) : this() => _sourceDuel = program;

    /// <summary>An isolated two-human host. No public roster entry or synthetic opponent.</summary>
    public static BattleSimulation CreateSourceDuel(SourceDuelProgram program, bool hidden)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (!hidden) throw new ArgumentException("Source duels are hidden only.", nameof(hidden));
        return new BattleSimulation(program);
    }

    public BattleState BeginSourceDuel() =>
        SourceDuelProgram.Snapshot.Begin(this, _sourceDuel ??
            throw new InvalidOperationException("A source duel requires an explicitly linked host."));

    private BattleStepResult StepSourceDuel(BattleState state, FrameInput input)
    {
        if (_sourceDuel == null) throw new NotSupportedException("Source duel requires its hidden simulator.");
        if (state.SourceDuel == null) throw new ArgumentException("Missing linked source duel state.", nameof(state));
        return state.SourceDuel.Advance(this, state, input);
    }
}
