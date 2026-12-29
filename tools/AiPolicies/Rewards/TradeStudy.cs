using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal static class TradeStudy
{
    private static FighterDefinition Fighter(string id, int damage, int stop) => new(id,
        [new CommandDefinition("press", [], InputBits.LightPunch)],
        [new MoveDefinition(id + "Jab", "press", 1, 1, 3, attacks:
            [new AttackDefinition(45, 60, 30, 30, damage: damage, hitstunFrames: 10,
                blockstunFrames: 6, hitstopFrames: stop)])],
        MovementDefinition.CreateDefault());

    internal static ReflectionStudy.Trial Play(bool knockout, bool guard = false)
    {
        if (knockout && guard) throw new ArgumentException("A guarded jab cannot cause a double KO.");
        // Distinct outgoing damage and opening health expose seat swaps and overkill.
        var roster = new FightRoster(Fighter("Left", 37, 2), Fighter("Right", 53, 4));
        var sim = new BattleSimulation(roster);
        var state = new BattleState(0, [
            new FighterState(0, 1000, knockout ? 23 : 1000, -30, 0, Facing.Right),
            new FighterState(1, 1000, knockout ? 17 : 1000, 30, 0, Facing.Left)
        ], BattleState.CurrentStateVersion);
        var frames = new List<ReflectionStudy.Frame>();
        // Keep both the frozen ticks and the first two ticks after the longer hitstop.
        while (!state.Round.IsFinished && state.Frame < 8)
        {
            var punch = state.Frame == 0 ? InputBits.LightPunch : InputBits.None;
            var step = sim.Step(state, new FrameInput(state.Frame, punch, guard ? InputBits.Right : punch));
            frames.Add(new(state, step));
            state = step.State;
        }
        return new(roster, frames);
    }
}
